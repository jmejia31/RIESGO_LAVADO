using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace RL.API.Features.MatricesRiesgos.Domain;

public sealed class FormularioValidador : IFormularioValidador
{
    private static readonly HashSet<string> TiposCanónicos = new(StringComparer.OrdinalIgnoreCase)
    {
        "texto", "numero", "fecha", "texto-largo", "selector-catalogo",
        "radio", "catalogo-multiple", "checkbox", "formula", "controles-vinculados", "mitigacion-vinculada"
    };

    private static readonly IReadOnlyDictionary<long, (string Clave, string Etiqueta, string Fuente, string Cardinalidad)> CamposMitigacion =
        new Dictionary<long, (string Clave, string Etiqueta, string Fuente, string Cardinalidad)>
        {
            [40] = ("plan_mitigacion_descripcion", "Plan de Mitigación/Acciones Correctivas", "RL_MR_PLANES.PLA_DESCRIPCION", "1:N"),
            [41] = ("cantidad_acciones_mitigacion", "No. Acciones de Mitigación", "COUNT(RL_MR_PLANES)", "1:1"),
            [42] = ("actividades_descripcion", "Actividades", "RL_MR_ACTIVIDADES.ACT_DESCRIPCION", "1:N"),
            [43] = ("cantidad_actividades", "Cantidad de Actividades", "COUNT(RL_MR_ACTIVIDADES)", "1:N"),
            [44] = ("plan_monitoreo_seguimiento", "Monitoreo/ Seguimiento", "RL_MR_PLANES.PLA_MONITOREO_SEGUIMIENTO", "1:N"),
            [45] = ("plan_responsables", "Responsables", "RL_MR_PLANES.PLA_RESPONSABLES", "1:N"),
            [46] = ("plan_fecha_inicio", "Fecha inicio", "RL_MR_PLANES.PLA_FECHA_INICIO", "1:N"),
            [47] = ("plan_fecha_fin", "Fecha final", "RL_MR_PLANES.PLA_FECHA_FIN", "1:N"),
            [48] = ("plan_recursos", "Recursos", "RL_MR_PLANES.PLA_RECURSOS", "1:N"),
            [49] = ("plan_presupuesto", "Presupuesto", "RL_MR_PLANES.PLA_PRESUPUESTO", "1:N")
        };

    private static readonly Dictionary<string, string> AliasTipos = new(StringComparer.OrdinalIgnoreCase)
    {
        ["numerico"] = "numero", ["numérico"] = "numero", ["entero"] = "numero", ["decimal"] = "numero",
        ["textarea"] = "texto-largo", ["area-texto"] = "texto-largo",
        ["catalogo"] = "selector-catalogo", ["select"] = "selector-catalogo", ["seleccion"] = "selector-catalogo",
        ["opciones"] = "radio", ["multiselect"] = "catalogo-multiple", ["seleccion-multiple"] = "catalogo-multiple",
        ["sino"] = "checkbox", ["bool"] = "checkbox", ["booleano"] = "checkbox",
        ["calculado"] = "formula", ["calculo-sistema"] = "formula", ["texto-calculado"] = "formula",
        ["referencia-controles"] = "controles-vinculados", ["controles-relacionados"] = "controles-vinculados",
        ["linked-controls"] = "controles-vinculados", ["repeater-controles"] = "controles-vinculados",
        ["planes-vinculados"] = "mitigacion-vinculada", ["actividades-vinculadas"] = "mitigacion-vinculada"
    };

    public Task<FormularioDefinitionValidationResult> ValidarDefinicionPublicableAsync(string jsonConfigFormulario)
    {
        var result = new FormularioDefinitionValidationResult();
        if (string.IsNullOrWhiteSpace(jsonConfigFormulario))
        {
            result.Errores.Add(new FormularioValidationError("JSON", "La definición del formulario es requerida."));
            return Task.FromResult(result);
        }

        try
        {
            using var document = JsonDocument.Parse(jsonConfigFormulario);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                result.Errores.Add(new FormularioValidationError("JSON", "La definición debe ser un objeto JSON."));
                return Task.FromResult(result);
            }

            JsonElement root = document.RootElement;
            if (root.TryGetProperty("definicionFormulario", out JsonElement nested))
            {
                if (nested.ValueKind != JsonValueKind.Object)
                {
                    result.Errores.Add(new FormularioValidationError("definicionFormulario", "La definición anidada debe ser un objeto."));
                    return Task.FromResult(result);
                }
                root = nested;
            }

            if (!root.TryGetProperty("secciones", out JsonElement sections) || sections.ValueKind != JsonValueKind.Array)
            {
                result.Errores.Add(new FormularioValidationError("secciones", "La definición debe contener un arreglo de secciones."));
                return Task.FromResult(result);
            }

            var fieldKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var fieldIdentityOwners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var canonicalIds = new HashSet<long>();
            var catalogKeys = LeerCatalogos(root, result);
            var calculationCatalogKeys = LeerCatalogosDeCalculo(root);

            foreach (JsonElement section in sections.EnumerateArray())
            {
                if (section.ValueKind != JsonValueKind.Object)
                {
                    result.Errores.Add(new FormularioValidationError("secciones", "Cada sección debe ser un objeto."));
                    continue;
                }
                if (!TryGetText(section, "clave", out string? sectionKey) && !TryGetText(section, "identificador", out sectionKey))
                    result.Errores.Add(new FormularioValidationError("secciones", "Cada sección requiere una clave."));
                if (!TryGetText(section, "titulo", out _))
                    result.Errores.Add(new FormularioValidationError("secciones", "Cada sección requiere un título."));
                if (!section.TryGetProperty("campos", out JsonElement fields) || fields.ValueKind != JsonValueKind.Array)
                {
                    result.Errores.Add(new FormularioValidationError("campos", "Cada sección requiere un arreglo de campos."));
                    continue;
                }
                if (fields.GetArrayLength() == 0)
                    result.Errores.Add(new FormularioValidationError(sectionKey ?? "secciones", "Las secciones vacías no pueden publicarse."));

                foreach (JsonElement field in fields.EnumerateArray())
                {
                    if (field.ValueKind != JsonValueKind.Object)
                    {
                        result.Errores.Add(new FormularioValidationError("campos", "Cada campo debe ser un objeto."));
                        continue;
                    }
                    if (!TryGetText(field, "clave", out string? key)
                        && !TryGetText(field, "rutaDatos", out key)
                        && !TryGetText(field, "identificador", out key))
                    {
                        result.Errores.Add(new FormularioValidationError("campo", "Cada campo requiere una clave técnica."));
                        continue;
                    }
                    if (!fieldKeys.Add(key!))
                        result.Errores.Add(new FormularioValidationError(key!, "La clave del campo está duplicada."));
                    foreach (string identity in new[]
                    {
                        key!,
                        TryGetText(field, "rutaDatos", out string? rutaDatos) ? rutaDatos! : string.Empty,
                        TryGetText(field, "identificador", out string? identificador) ? identificador! : string.Empty,
                        TryGetText(field, "id", out string? id) ? id! : string.Empty
                    }.Where(value => !string.IsNullOrWhiteSpace(value)))
                    {
                        if (fieldIdentityOwners.TryGetValue(identity, out string? owner)
                            && !owner.Equals(key, StringComparison.OrdinalIgnoreCase))
                        {
                            result.Errores.Add(new FormularioValidationError(
                                key!,
                                $"La identidad '{identity}' colisiona con el campo '{owner}'."));
                        }
                        else
                        {
                            fieldIdentityOwners[identity] = key!;
                        }
                    }
                    if (!TryGetText(field, "etiqueta", out _))
                        result.Errores.Add(new FormularioValidationError(key!, "El campo requiere una etiqueta."));
                    if (!TryGetText(field, "tipo", out string? rawType))
                    {
                        result.Errores.Add(new FormularioValidationError(key!, "El campo requiere un tipo."));
                        continue;
                    }
                    string normalizedType = NormalizarTipo(rawType!);
                    if (!TiposCanónicos.Contains(normalizedType))
                        result.Errores.Add(new FormularioValidationError(key!, "El tipo de campo no está soportado por el runtime."));

                    if (TryGetInt(field, "campoCanonicoId", out long canonicalId))
                        ValidarCampoCanonico(field, key!, normalizedType, canonicalId, canonicalIds, catalogKeys, result);

                    if (normalizedType == "controles-vinculados")
                    {
                        if (!TryGetInt(field, "campoCanonicoId", out long campoCanonicoId) || campoCanonicoId != 32)
                            result.Errores.Add(new FormularioValidationError(key!, "El campo de controles vinculados debe declarar campoCanonicoId=32."));
                        if (!TryGetText(field, "fuenteVinculada", out string? fuente) || !string.Equals(fuente, "RL_MR_CONTROLES_RIESGO.CON_AUTOMATIZACION", StringComparison.Ordinal))
                            result.Errores.Add(new FormularioValidationError(key!, "El campo de controles vinculados requiere la fuente institucional de automatización."));
                        if (!TryGetText(field, "cardinalidad", out string? cardinalidad) || !string.Equals(cardinalidad, "1:N", StringComparison.Ordinal))
                            result.Errores.Add(new FormularioValidationError(key!, "El campo de controles vinculados debe declarar cardinalidad 1:N."));
                        if (field.TryGetProperty("obligatorio", out JsonElement obligatorio) && obligatorio.ValueKind == JsonValueKind.True)
                            result.Errores.Add(new FormularioValidationError(key!, "El campo de controles vinculados no puede ser obligatorio."));
                        if (!field.TryGetProperty("soloLectura", out JsonElement soloLectura) || soloLectura.ValueKind != JsonValueKind.True)
                            result.Errores.Add(new FormularioValidationError(key!, "El campo de controles vinculados debe ser de solo lectura."));
                        if (field.TryGetProperty("persistirRespuesta", out JsonElement persistir) && persistir.ValueKind != JsonValueKind.False)
                            result.Errores.Add(new FormularioValidationError(key!, "El campo de controles vinculados no puede persistir una respuesta escalar."));
                    }

                    if (normalizedType == "mitigacion-vinculada")
                    {
                        ValidarCampoMitigacion(field, key!, result);
                    }

                    if (normalizedType is "selector-catalogo" or "catalogo-multiple")
                    {
                        if (TryGetText(field, "codigoCatalogo", out string? catalogRef)
                            || TryGetText(field, "catalogoCodigo", out catalogRef)
                            || TryGetText(field, "catalogo", out catalogRef))
                        {
                            if (!catalogKeys.Contains(catalogRef!))
                                result.Errores.Add(new FormularioValidationError(key!, "La referencia de catálogo no existe en el snapshot de la definición."));
                            else if (calculationCatalogKeys.Contains(catalogRef!))
                                result.Errores.Add(new FormularioValidationError(key!, "Un catálogo con rol semántico de cálculo no puede asociarse como catálogo de captura."));
                        }
                    }

                    if (normalizedType == "formula" || TryGetText(field, "formula", out _))
                    {
                        if (!TryGetText(field, "formula", out string? formula)
                            && !TryGetText(field, "calculo", out formula)
                            && !TryGetText(field, "referenciaCalculo", out formula))
                        {
                            if (!TieneFormulaCentral(field))
                                result.Errores.Add(new FormularioValidationError(key!, "El campo fórmula requiere una expresión o una vinculación central versionada."));
                        }
                        else if (string.IsNullOrWhiteSpace(formula))
                        {
                            if (!TieneFormulaCentral(field))
                                result.Errores.Add(new FormularioValidationError(key!, "La expresión fórmula no puede estar vacía."));
                        }
                    }
                }
            }

            // El parser/AST semántico es la única fuente de verdad para fórmulas.
            // Se ejecuta después de recolectar todos los campos para permitir
            // referencias a campos declarados posteriormente en el JSON.
            foreach (FormulaDiagnostic error in new FormulaEngine().ValidateDefinition(jsonConfigFormulario))
                result.Errores.Add(new FormularioValidationError(error.Field, error.Code.ToString()));
        }
        catch (JsonException ex)
        {
            result.Errores.Add(new FormularioValidationError("JSON", $"La definición no es JSON válido: {ex.Message}"));
        }
        return Task.FromResult(result);
    }

    private static HashSet<string> LeerCatalogos(JsonElement root, FormularioDefinitionValidationResult result)
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!root.TryGetProperty("catalogos", out JsonElement catalogs)) return keys;
        if (catalogs.ValueKind != JsonValueKind.Array)
        {
            result.Errores.Add(new FormularioValidationError("catalogos", "El snapshot de catálogos debe ser un arreglo."));
            return keys;
        }
        foreach (JsonElement catalog in catalogs.EnumerateArray())
        {
            if (catalog.ValueKind != JsonValueKind.Object || !TryGetText(catalog, "codigo", out string? code))
            {
                result.Errores.Add(new FormularioValidationError("catalogos", "Cada catálogo requiere un código."));
                continue;
            }
            if (!keys.Add(code!)) result.Errores.Add(new FormularioValidationError(code!, "El código de catálogo está duplicado."));
        }
        return keys;
    }

    private static HashSet<string> LeerCatalogosDeCalculo(JsonElement root)
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!root.TryGetProperty("catalogos", out JsonElement catalogs) || catalogs.ValueKind != JsonValueKind.Array)
            return keys;
        foreach (JsonElement catalog in catalogs.EnumerateArray())
        {
            if (catalog.ValueKind != JsonValueKind.Object || !TryGetText(catalog, "codigo", out string? code))
                continue;
            string? rol = LeerRolSemanticoCatalogo(catalog);
            if (string.Equals(rol, "CALCULO", StringComparison.OrdinalIgnoreCase))
                keys.Add(code!);
        }
        return keys;
    }

    private static string? LeerRolSemanticoCatalogo(JsonElement catalog)
    {
        if (catalog.TryGetProperty("metadatosOriginales", out JsonElement meta) && meta.ValueKind == JsonValueKind.Object)
        {
            if (TryGetText(meta, "rolSemantico", out string? rol) || TryGetText(meta, "rol_semantico", out rol))
                return rol?.Trim();
            if (meta.TryGetProperty("metadatosOriginales", out JsonElement nested) && nested.ValueKind == JsonValueKind.Object
                && (TryGetText(nested, "rolSemantico", out string? nestedRol) || TryGetText(nested, "rol_semantico", out nestedRol)))
                return nestedRol?.Trim();
        }
        return TryGetText(catalog, "rolSemantico", out string? direct) || TryGetText(catalog, "rol_semantico", out direct)
            ? direct?.Trim()
            : null;
    }

    private static string NormalizarTipo(string raw) =>
        AliasTipos.TryGetValue(raw.Trim().ToLowerInvariant().Replace('_', '-'), out string? normalized)
            ? normalized
            : raw.Trim().ToLowerInvariant().Replace('_', '-');

    private static void ValidarCampoMitigacion(JsonElement field, string key, FormularioDefinitionValidationResult result)
    {
        if (!TryGetInt(field, "campoCanonicoId", out long id) || !CamposMitigacion.TryGetValue(id, out var esperado))
        {
            result.Errores.Add(new FormularioValidationError(key, "El campo de mitigación vinculado debe declarar un campoCanonicoId institucional entre 40 y 49."));
            return;
        }

        if (!TryGetText(field, "clave", out string? clave) || !string.Equals(clave, esperado.Clave, StringComparison.Ordinal))
            result.Errores.Add(new FormularioValidationError(key, $"El campo institucional {id} requiere la clave técnica {esperado.Clave}."));
        ValidarEtiquetaVisible(field, key, esperado.Etiqueta, result);
        if (!TryGetText(field, "fuenteVinculada", out string? fuente) || !string.Equals(fuente, esperado.Fuente, StringComparison.Ordinal))
            result.Errores.Add(new FormularioValidationError(key, $"El campo institucional {id} requiere la fuente operativa autorizada."));
        if (!TryGetText(field, "cardinalidad", out string? cardinalidad) || !string.Equals(cardinalidad, esperado.Cardinalidad, StringComparison.Ordinal))
            result.Errores.Add(new FormularioValidationError(key, $"El campo institucional {id} requiere cardinalidad {esperado.Cardinalidad}."));
        if (field.TryGetProperty("obligatorio", out JsonElement obligatorio) && obligatorio.ValueKind == JsonValueKind.True)
            result.Errores.Add(new FormularioValidationError(key, "Los campos de mitigación vinculados no pueden ser obligatorios."));
        if (!field.TryGetProperty("soloLectura", out JsonElement soloLectura) || soloLectura.ValueKind != JsonValueKind.True)
            result.Errores.Add(new FormularioValidationError(key, "Los campos de mitigación vinculados deben ser de solo lectura."));
        if (field.TryGetProperty("persistirRespuesta", out JsonElement persistir) && persistir.ValueKind != JsonValueKind.False)
            result.Errores.Add(new FormularioValidationError(key, "Los campos de mitigación vinculados no pueden persistir respuestas escalares."));
    }

    private static void ValidarCampoCanonico(
        JsonElement field,
        string key,
        string normalizedType,
        long canonicalId,
        ISet<long> canonicalIds,
        ISet<string> catalogKeys,
        FormularioDefinitionValidationResult result)
    {
        if (!canonicalIds.Add(canonicalId))
        {
            result.Errores.Add(new FormularioValidationError(key, $"El campo canónico {canonicalId} está duplicado en la definición."));
            return;
        }

        if (!CampoCanonicoRegistry.TryGet(canonicalId, out CampoCanonicoRegistro? expected) || expected is null)
        {
            result.Errores.Add(new FormularioValidationError(key, $"El campo canónico {canonicalId} no existe en el registro institucional de campos."));
            return;
        }

        ValidarEtiquetaVisible(field, key, expected.Etiqueta, result);

        if (!string.Equals(key, expected.ClaveBuilder, StringComparison.Ordinal))
            result.Errores.Add(new FormularioValidationError(key, $"El campo canónico {canonicalId} requiere la clave técnica {expected.ClaveBuilder}."));
        if (TryGetText(field, "claveCanonica", out string? canonicalKey)
            && !string.Equals(canonicalKey, expected.ClaveCanonica, StringComparison.Ordinal))
            result.Errores.Add(new FormularioValidationError(key, "La clave canónica no coincide con el registro institucional."));
        ValidarPropiedadInstitucional(field, key, "fuenteInstitucional", expected.Fuente, result);
        ValidarPropiedadInstitucional(field, key, "atributoInstitucional", expected.AtributoFuente, result);
        if (TryGetText(field, "fuenteVinculada", out string? linkedSource)
            && !string.Equals(linkedSource, expected.AtributoFuente, StringComparison.Ordinal))
            result.Errores.Add(new FormularioValidationError(key, "La fuente vinculada no está autorizada para el campo canónico."));
        if (TryGetText(field, "cardinalidad", out string? cardinality)
            && !string.Equals(cardinality, expected.CardinalidadBuilder, StringComparison.Ordinal))
            result.Errores.Add(new FormularioValidationError(key, $"El campo canónico {canonicalId} requiere cardinalidad {expected.CardinalidadBuilder}."));
        ValidarPropiedadInstitucional(field, key, "modoInstitucional", expected.Modo, result);
        ValidarPropiedadInstitucional(field, key, "tipoDatoInstitucional", expected.TipoDato, result);
        ValidarPropiedadInstitucional(field, key, "condicionalidad", expected.Condicionalidad, result);

        string[] declaredCatalogCodes = new[] { "codigoCatalogo", "catalogoCodigo", "catalogo" }
            .Select(propiedad => TryGetText(field, propiedad, out string? value) ? value!.Trim() : null)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (declaredCatalogCodes.Length > 1)
            result.Errores.Add(new FormularioValidationError(key, $"El campo canónico {canonicalId} declara códigos de catálogo en conflicto."));

        string? dualCatalog = canonicalId switch
        {
            3 => "MR_AREA_PRINCIPAL",
            14 => "MR_AREA_RESPONSABLE",
            _ => null
        };
        bool dualTextInitial = dualCatalog is not null
            && string.Equals(normalizedType, "texto", StringComparison.OrdinalIgnoreCase)
            && declaredCatalogCodes.Length == 0;
        if (dualCatalog is not null
            && string.Equals(normalizedType, "texto", StringComparison.OrdinalIgnoreCase)
            && declaredCatalogCodes.Length > 0)
            result.Errores.Add(new FormularioValidationError(key, $"El campo institucional {canonicalId} en representación texto no admite catálogo."));

        bool dualSelectorDeclarado = dualCatalog is not null
            && string.Equals(normalizedType, "selector-catalogo", StringComparison.OrdinalIgnoreCase);
        if (!string.Equals(normalizedType, expected.TipoBuilder, StringComparison.OrdinalIgnoreCase)
            && !dualTextInitial && !dualSelectorDeclarado)
            result.Errores.Add(new FormularioValidationError(key, $"El campo canónico {canonicalId} requiere representación {expected.TipoBuilder}."));

        if (expected.Protegido)
        {
            if (!field.TryGetProperty("soloLectura", out JsonElement readonlyValue) || readonlyValue.ValueKind != JsonValueKind.True)
                result.Errores.Add(new FormularioValidationError(key, "Los campos canónicos protegidos deben ser de solo lectura."));
            if (!field.TryGetProperty("persistirRespuesta", out JsonElement persistValue) || persistValue.ValueKind != JsonValueKind.False)
                result.Errores.Add(new FormularioValidationError(key, "Los campos canónicos protegidos no pueden persistir respuestas escalares."));
            if (expected.Modo.Equals("CALCULATED", StringComparison.OrdinalIgnoreCase))
            {
                if (TryGetText(field, "formulaModo", out string? formulaMode)
                    && !string.Equals(formulaMode, "central", StringComparison.OrdinalIgnoreCase))
                    result.Errores.Add(new FormularioValidationError(key, "Las fórmulas institucionales calculadas deben utilizar una vinculación central versionada."));
                if (TryGetText(field, "formula", out _)
                    || TryGetText(field, "calculo", out _)
                    || TryGetText(field, "referenciaCalculo", out _))
                    result.Errores.Add(new FormularioValidationError(key, "No se permite reemplazar una fórmula institucional protegida con una expresión manual."));
                if (field.TryGetProperty("permiteValorManual", out JsonElement manual) && manual.ValueKind == JsonValueKind.True)
                    result.Errores.Add(new FormularioValidationError(key, "Los campos calculados institucionales no admiten valores manuales."));
            }

            return;
        }

        // Las posiciones de captura manual siguen siendo configurables, pero
        // su contrato institucional no puede convertirse en un campo
        // opcional, de solo lectura o no persistible mediante JSON manipulado.
        if (expected.Requiredness.Equals("REQUIRED", StringComparison.OrdinalIgnoreCase)
            && (!field.TryGetProperty("obligatorio", out JsonElement required) || required.ValueKind != JsonValueKind.True))
        {
            result.Errores.Add(new FormularioValidationError(key, "El campo canónico requerido debe declararse obligatorio."));
        }
        if (field.TryGetProperty("soloLectura", out JsonElement readonlyInput) && readonlyInput.ValueKind == JsonValueKind.True)
            result.Errores.Add(new FormularioValidationError(key, "Los campos canónicos de captura no pueden ser de solo lectura."));
        if (field.TryGetProperty("persistirRespuesta", out JsonElement persistInput) && persistInput.ValueKind != JsonValueKind.True)
            result.Errores.Add(new FormularioValidationError(key, "Los campos canónicos de captura deben persistir la respuesta."));
        if ((expected.TipoDato.Equals("CATALOG", StringComparison.OrdinalIgnoreCase) && !dualTextInitial)
            || dualSelectorDeclarado)
        {
            if (expected.TipoDato.Equals("CATALOG", StringComparison.OrdinalIgnoreCase)
                && field.TryGetProperty("permiteValorManual", out JsonElement manualInput)
                && manualInput.ValueKind == JsonValueKind.True)
                result.Errores.Add(new FormularioValidationError(key, "Los catálogos institucionales no admiten valores manuales."));
            if (!TryGetText(field, "codigoCatalogo", out string? catalogCode)
                && !TryGetText(field, "catalogoCodigo", out catalogCode)
                && !TryGetText(field, "catalogo", out catalogCode))
            {
                result.Errores.Add(new FormularioValidationError(key, "El campo canónico de catálogo requiere un snapshot asociado."));
            }
            else if (!catalogKeys.Contains(catalogCode!))
            {
                result.Errores.Add(new FormularioValidationError(key, "La referencia de catálogo institucional no existe en el snapshot."));
            }
            else if (dualCatalog is not null && !string.Equals(catalogCode, dualCatalog, StringComparison.Ordinal))
            {
                result.Errores.Add(new FormularioValidationError(key, $"El campo canónico {canonicalId} solo admite la identidad exacta {dualCatalog}."));
            }
            else if (!MatrizRiesgosCatalogoCanonico.EsCatalogoCompatibleConCampo(canonicalId, catalogCode))
            {
                result.Errores.Add(new FormularioValidationError(key, $"El catálogo '{catalogCode}' no es compatible con el contrato institucional del campo {canonicalId}."));
            }
        }
    }

    private static void ValidarPropiedadInstitucional(
        JsonElement field,
        string key,
        string property,
        string expected,
        FormularioDefinitionValidationResult result)
    {
        if (field.TryGetProperty(property, out JsonElement value)
            && value.ValueKind == JsonValueKind.String
            && !string.Equals(value.GetString(), expected, StringComparison.Ordinal))
            result.Errores.Add(new FormularioValidationError(key, $"La propiedad institucional {property} no coincide con el registro autorizado."));
    }

    private static void ValidarEtiquetaVisible(
        JsonElement field,
        string key,
        string etiquetaCanonica,
        FormularioDefinitionValidationResult result)
    {
        if (TryGetText(field, "etiquetaCanonica", out string? etiquetaDeclarada)
            && !string.Equals(etiquetaDeclarada, etiquetaCanonica, StringComparison.Ordinal))
        {
            result.Errores.Add(new FormularioValidationError(key, "La etiqueta canónica institucional no puede modificarse."));
        }

        if (!TryGetText(field, "etiqueta", out string? etiquetaVisible)) return;

        bool contieneCaracterDeControl = false;
        foreach (char caracter in etiquetaVisible!)
        {
            if (!char.IsControl(caracter)) continue;
            contieneCaracterDeControl = true;
            break;
        }

        if (etiquetaVisible!.Length > 160 || contieneCaracterDeControl)
        {
            result.Errores.Add(new FormularioValidationError(key, "La etiqueta visible debe tener como máximo 160 caracteres y no contener caracteres de control."));
        }
    }

    private static bool TryGetText(JsonElement element, string property, out string? value)
    {
        if (element.TryGetProperty(property, out JsonElement candidate) && candidate.ValueKind == JsonValueKind.String)
        {
            value = candidate.GetString();
            return !string.IsNullOrWhiteSpace(value);
        }
        value = null;
        return false;
    }

    private static bool TryGetInt(JsonElement element, string property, out long value)
    {
        if (element.TryGetProperty(property, out JsonElement candidate)
            && candidate.ValueKind == JsonValueKind.Number
            && candidate.TryGetInt64(out value))
        {
            return true;
        }
        value = 0;
        return false;
    }

    public Task<FormularioValidationResult> ValidarRespuestasAsync(
        string jsonRespuestas,
        string jsonConfigFormulario,
        bool permitirObligatoriosPendientes = false)
    {
        var result = new FormularioValidationResult();

        if (string.IsNullOrWhiteSpace(jsonConfigFormulario))
        {
            result.Errores.Add(new FormularioValidationError("Configuracion", "La configuración del formulario es requerida."));
            return Task.FromResult(result);
        }

        if (string.IsNullOrWhiteSpace(jsonRespuestas))
        {
            jsonRespuestas = "{}";
        }

        try
        {
            using var configDoc = JsonDocument.Parse(jsonConfigFormulario);
            using var respuestasDoc = JsonDocument.Parse(jsonRespuestas);

            JsonElement configRoot = configDoc.RootElement;
            if (configRoot.ValueKind == JsonValueKind.Object
                && configRoot.TryGetProperty("definicionFormulario", out JsonElement nestedConfig)
                && nestedConfig.ValueKind == JsonValueKind.Object)
            {
                configRoot = nestedConfig;
            }

            var camposDefinidos = ObtenerCamposDefinidos(configRoot);
            var respuestasDict = ObtenerRespuestas(respuestasDoc.RootElement);

            // 1. Validar campos sucios (propiedades del payload de entrada no declaradas en la plantilla ni por su clave canónica ni aliases)
            foreach (var key in respuestasDict.Keys)
            {
                if (!camposDefinidos.ContainsKey(key))
                {
                    result.Errores.Add(new FormularioValidationError(key, $"La propiedad '{key}' no está definida en la estructura del formulario."));
                }
                else if (camposDefinidos[key].NoPersistible)
                {
                    result.Errores.Add(new FormularioValidationError(key, $"La propiedad '{key}' es una proyección institucional y no admite respuestas escalares."));
                }
            }

            // 2. Validar cada campo definido en la plantilla
            foreach (var kvp in camposDefinidos)
            {
                string campoId = kvp.Key;
                var metadatos = kvp.Value;

                if (metadatos.NoPersistible) continue;

                // Los campos ocultos por condiciones de visibilidad no son exigibles ni bloquean el guardado.
                if (!EsCampoVisible(metadatos, respuestasDict))
                {
                    continue;
                }

                bool existe = BuscarValorEnRespuestas(respuestasDict, metadatos, out JsonElement valorElemento);
                bool esNuloOVacio = !existe || valorElemento.ValueKind == JsonValueKind.Null || 
                                    (valorElemento.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(valorElemento.GetString()));

                // A. Validar obligatoriedad
                if (metadatos.Obligatorio && esNuloOVacio)
                {
                    if (permitirObligatoriosPendientes)
                    {
                        result.ObligatoriosPendientes.Add(campoId);
                    }
                    else
                    {
                        result.Errores.Add(new FormularioValidationError(campoId, $"El campo '{metadatos.Etiqueta}' es obligatorio."));
                    }
                    continue;
                }

                if (esNuloOVacio)
                {
                    continue;
                }

                // B. Validar tipo de datos y formato
                switch (metadatos.Tipo.ToLowerInvariant())
                {
                    case "numero":
                    case "numérico":
                        if (valorElemento.ValueKind != JsonValueKind.Number && 
                            !(valorElemento.ValueKind == JsonValueKind.String && double.TryParse(valorElemento.GetString(), out _)))
                        {
                            result.Errores.Add(new FormularioValidationError(campoId, $"El campo '{metadatos.Etiqueta}' debe ser un valor numérico."));
                        }
                        break;

                    case "texto":
                    case "texto-largo":
                        if (valorElemento.ValueKind != JsonValueKind.String)
                        {
                            result.Errores.Add(new FormularioValidationError(campoId, $"El campo '{metadatos.Etiqueta}' debe ser de tipo texto."));
                        }
                        break;

                    case "selector-catalogo":
                    case "catalogo":
                        if (valorElemento.ValueKind != JsonValueKind.String && valorElemento.ValueKind != JsonValueKind.Number)
                        {
                            result.Errores.Add(new FormularioValidationError(campoId, $"El campo '{metadatos.Etiqueta}' debe ser de tipo texto o número."));
                        }
                        else
                        {
                            string codigo = valorElemento.ValueKind == JsonValueKind.Number
                                ? valorElemento.GetRawText()
                                : valorElemento.GetString() ?? string.Empty;

                            if (!metadatos.PermiteValorManual && metadatos.OpcionesCatalogo.Count > 0 && !metadatos.OpcionesCatalogo.Contains(codigo))
                            {
                                result.Errores.Add(new FormularioValidationError(campoId, $"El valor '{codigo}' no corresponde a un código válido del catálogo para el campo '{metadatos.Etiqueta}'."));
                            }
                        }
                        break;

                    case "catalogo-multiple":
                        if (valorElemento.ValueKind != JsonValueKind.Array)
                        {
                            result.Errores.Add(new FormularioValidationError(campoId, $"El campo '{metadatos.Etiqueta}' debe ser una lista de enteros (catálogo múltiple)."));
                        }
                        else
                        {
                            foreach (var element in valorElemento.EnumerateArray())
                            {
                                bool esEntero = element.ValueKind == JsonValueKind.Number ||
                                                (element.ValueKind == JsonValueKind.String && long.TryParse(element.GetString(), out _));

                                if (metadatos.OpcionesCatalogo.Count == 0 && !esEntero)
                                {
                                    result.Errores.Add(new FormularioValidationError(campoId, $"Todos los elementos del campo '{metadatos.Etiqueta}' deben ser números enteros."));
                                    break;
                                }

                                string codigo = element.ValueKind == JsonValueKind.Number ? element.GetRawText() : element.GetString() ?? string.Empty;
                                if (metadatos.OpcionesCatalogo.Count > 0 && !metadatos.OpcionesCatalogo.Contains(codigo))
                                {
                                    result.Errores.Add(new FormularioValidationError(campoId, $"El valor '{codigo}' en el campo '{metadatos.Etiqueta}' no corresponde a un código válido del catálogo."));
                                    break;
                                }
                            }
                        }
                        break;
                }

                // C. Validar Expresión Regular (si aplica)
                if (!string.IsNullOrWhiteSpace(metadatos.RegexValidacion) && valorElemento.ValueKind == JsonValueKind.String)
                {
                    string valorTexto = valorElemento.GetString() ?? string.Empty;
                    try
                    {
                        if (!Regex.IsMatch(valorTexto, metadatos.RegexValidacion, RegexOptions.CultureInvariant | RegexOptions.IgnoreCase))
                        {
                            result.Errores.Add(new FormularioValidationError(campoId, $"El valor del campo '{metadatos.Etiqueta}' no cumple con el formato requerido."));
                        }
                    }
                    catch (ArgumentException)
                    {
                        result.Errores.Add(new FormularioValidationError(campoId, $"Expresión regular de validación inválida configurada para el campo '{metadatos.Etiqueta}'."));
                    }
                }
            }
        }
        catch (JsonException ex)
        {
            result.Errores.Add(new FormularioValidationError("JSON", $"Error en el formato de los datos JSON: {ex.Message}"));
        }

        return Task.FromResult(result);
    }

    private static bool BuscarValorEnRespuestas(
        Dictionary<string, JsonElement> respuestas,
        CampoMetadatos metadatos,
        out JsonElement valorElemento)
    {
        if (respuestas.TryGetValue(metadatos.Id, out valorElemento)) return true;
        foreach (string alias in metadatos.Aliases)
        {
            if (respuestas.TryGetValue(alias, out valorElemento)) return true;
        }
        valorElemento = default;
        return false;
    }

    private static Dictionary<string, CampoMetadatos> ObtenerCamposDefinidos(JsonElement rootElement)
    {
        var campos = new Dictionary<string, CampoMetadatos>(StringComparer.OrdinalIgnoreCase);

        if (rootElement.ValueKind != JsonValueKind.Object || !rootElement.TryGetProperty("secciones", out JsonElement seccionesElement) || seccionesElement.ValueKind != JsonValueKind.Array)
        {
            return campos;
        }

        var catalogosRaiz = ExtraerCatalogosRaiz(rootElement);

        foreach (var seccion in seccionesElement.EnumerateArray())
        {
            if (seccion.ValueKind == JsonValueKind.Object && seccion.TryGetProperty("campos", out JsonElement camposElement) && camposElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var campo in camposElement.EnumerateArray())
                {
                    if (campo.ValueKind != JsonValueKind.Object) continue;

                    string id = ObtenerPropiedadString(campo, "clave") ??
                               ObtenerPropiedadString(campo, "rutaDatos") ??
                               ObtenerPropiedadString(campo, "identificador") ??
                               ObtenerPropiedadString(campo, "id") ?? string.Empty;

                    if (string.IsNullOrWhiteSpace(id)) continue;

                    var aliases = new List<string>();
                    AgregarAliasSiDifiere(aliases, id, ObtenerPropiedadString(campo, "clave"));
                    AgregarAliasSiDifiere(aliases, id, ObtenerPropiedadString(campo, "rutaDatos"));
                    AgregarAliasSiDifiere(aliases, id, ObtenerPropiedadString(campo, "identificador"));
                    AgregarAliasSiDifiere(aliases, id, ObtenerPropiedadString(campo, "id"));

                    string etiqueta = ObtenerPropiedadString(campo, "etiqueta") ?? id;
                    string tipo = NormalizarTipo(ObtenerPropiedadString(campo, "tipo") ?? "texto");
                    bool obligatorio = campo.TryGetProperty("obligatorio", out JsonElement oblProp) && oblProp.ValueKind == JsonValueKind.True;
                    bool permiteValorManual = campo.TryGetProperty("permiteValorManual", out JsonElement manualProp) && manualProp.ValueKind == JsonValueKind.True;
                    string regex = ObtenerPropiedadString(campo, "regexValidacion") ?? ObtenerPropiedadString(campo, "expresionValidacion") ?? string.Empty;

                    var opciones = ExtraerCodicesOpciones(campo, catalogosRaiz);

                    bool noPersistible = tipo.Equals("controles-vinculados", StringComparison.OrdinalIgnoreCase)
                        || tipo.Equals("mitigacion-vinculada", StringComparison.OrdinalIgnoreCase)
                        || (campo.TryGetProperty("persistirRespuesta", out JsonElement persistirProp) && persistirProp.ValueKind == JsonValueKind.False);
                    var condiciones = ExtraerCondicionesVisibilidad(campo);
                    var metadatos = new CampoMetadatos(id, etiqueta, tipo, obligatorio, permiteValorManual, regex, aliases, opciones, noPersistible, condiciones);
                    campos[id] = metadatos;
                    foreach (string alias in aliases)
                    {
                        campos[alias] = metadatos;
                    }
                }
            }
        }

        return campos;
    }

    private static Dictionary<string, HashSet<string>> ExtraerCatalogosRaiz(JsonElement rootElement)
    {
        var catalogosMap = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        if (rootElement.TryGetProperty("catalogos", out JsonElement catalogosProp) && catalogosProp.ValueKind == JsonValueKind.Array)
        {
            foreach (var cat in catalogosProp.EnumerateArray())
            {
                if (cat.ValueKind != JsonValueKind.Object) continue;

                string? codigoCat = ObtenerPropiedadString(cat, "codigo") ?? ObtenerPropiedadString(cat, "id");
                if (string.IsNullOrWhiteSpace(codigoCat)) continue;

                var codigos = new HashSet<string>(StringComparer.Ordinal);

                if (cat.TryGetProperty("elementos", out JsonElement elemProp) && elemProp.ValueKind == JsonValueKind.Array)
                {
                    foreach (var elem in elemProp.EnumerateArray())
                    {
                        if (elem.ValueKind == JsonValueKind.Object)
                        {
                            string? codigo = ObtenerPropiedadString(elem, "codigo") ?? ObtenerPropiedadString(elem, "value") ?? ObtenerPropiedadString(elem, "id");
                            if (codigo is not null)
                            {
                                codigos.Add(codigo);
                            }
                        }
                        else if (elem.ValueKind == JsonValueKind.String)
                        {
                            codigos.Add(elem.GetString()!);
                        }
                        else if (elem.ValueKind == JsonValueKind.Number)
                        {
                            codigos.Add(elem.GetRawText());
                        }
                    }
                }
                else if (cat.TryGetProperty("opciones", out JsonElement opProp) && opProp.ValueKind == JsonValueKind.Array)
                {
                    foreach (var op in opProp.EnumerateArray())
                    {
                        if (op.ValueKind == JsonValueKind.Object)
                        {
                            string? codigo = ObtenerPropiedadString(op, "codigo") ?? ObtenerPropiedadString(op, "value") ?? ObtenerPropiedadString(op, "id");
                            if (codigo is not null)
                            {
                                codigos.Add(codigo);
                            }
                        }
                        else if (op.ValueKind == JsonValueKind.String)
                        {
                            codigos.Add(op.GetString()!);
                        }
                        else if (op.ValueKind == JsonValueKind.Number)
                        {
                            codigos.Add(op.GetRawText());
                        }
                    }
                }

                catalogosMap[codigoCat] = codigos;
            }
        }

        return catalogosMap;
    }

    private static string? ObtenerPropiedadString(JsonElement element, string propName)
    {
        if (element.TryGetProperty(propName, out JsonElement prop) && prop.ValueKind == JsonValueKind.String)
        {
            return prop.GetString();
        }
        return null;
    }

    private static bool TieneFormulaCentral(JsonElement field)
    {
        bool versionIdValido = field.TryGetProperty("formulaVersionId", out JsonElement versionId)
            && versionId.TryGetInt64(out long id)
            && id > 0;
        string? codigo = ObtenerPropiedadString(field, "formulaCodigo");
        return versionIdValido && !string.IsNullOrWhiteSpace(codigo);
    }

    private static void AgregarAliasSiDifiere(List<string> aliases, string idPrincipal, string? aliasCandidato)
    {
        if (!string.IsNullOrWhiteSpace(aliasCandidato) &&
            !string.Equals(idPrincipal, aliasCandidato, StringComparison.OrdinalIgnoreCase) &&
            !aliases.Contains(aliasCandidato, StringComparer.OrdinalIgnoreCase))
        {
            aliases.Add(aliasCandidato);
        }
    }

    private static HashSet<string> ExtraerCodicesOpciones(JsonElement campo, Dictionary<string, HashSet<string>> catalogosRaiz)
    {
        var codigos = new HashSet<string>(StringComparer.Ordinal);
        if (campo.TryGetProperty("opciones", out JsonElement opcionesProp) && opcionesProp.ValueKind == JsonValueKind.Array)
        {
            foreach (var op in opcionesProp.EnumerateArray())
            {
                if (op.ValueKind == JsonValueKind.Object)
                {
                    string? codigo = ObtenerPropiedadString(op, "codigo") ?? ObtenerPropiedadString(op, "value") ?? ObtenerPropiedadString(op, "id");
                    if (codigo is not null)
                    {
                        codigos.Add(codigo);
                    }
                }
                else if (op.ValueKind == JsonValueKind.String)
                {
                    codigos.Add(op.GetString()!);
                }
                else if (op.ValueKind == JsonValueKind.Number)
                {
                    codigos.Add(op.GetRawText());
                }
            }
        }

        string? codigoCatalogoRef = ObtenerPropiedadString(campo, "codigoCatalogo") ?? ObtenerPropiedadString(campo, "catalogoId");
        if (!string.IsNullOrWhiteSpace(codigoCatalogoRef) && catalogosRaiz.TryGetValue(codigoCatalogoRef, out var opcionesReferenciadas))
        {
            foreach (var cod in opcionesReferenciadas)
            {
                codigos.Add(cod);
            }
        }

        return codigos;
    }

    private static Dictionary<string, JsonElement> ObtenerRespuestas(JsonElement rootElement)
    {
        var respuestas = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);

        if (rootElement.ValueKind != JsonValueKind.Object)
        {
            return respuestas;
        }

        foreach (var prop in rootElement.EnumerateObject())
        {
            respuestas[prop.Name] = prop.Value;
        }

        return respuestas;
    }

    private static List<CondicionVisibilidad> ExtraerCondicionesVisibilidad(JsonElement campo)
    {
        var lista = new List<CondicionVisibilidad>();

        if (TryGetPropertyIgnoreCase(campo, "condiciones", out JsonElement condsEl) && condsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement cond in condsEl.EnumerateArray())
            {
                if (cond.ValueKind == JsonValueKind.Object && TryLeerCondicion(cond, out CondicionVisibilidad? parsed) && parsed is not null)
                {
                    lista.Add(parsed);
                }
            }
        }

        if (TryGetPropertyIgnoreCase(campo, "mostrarSi", out JsonElement showIfEl) && showIfEl.ValueKind == JsonValueKind.Object)
        {
            if (TryLeerCondicion(showIfEl, out CondicionVisibilidad? parsed) && parsed is not null)
            {
                lista.Add(parsed);
            }
        }

        return lista;
    }

    private static bool TryLeerCondicion(JsonElement cond, out CondicionVisibilidad? result)
    {
        result = null;
        string? campoObjetivo = ObtenerPropiedadStringIgnoreCase(cond, "campo")
            ?? ObtenerPropiedadStringIgnoreCase(cond, "campoClave")
            ?? ObtenerPropiedadStringIgnoreCase(cond, "clave");
        if (string.IsNullOrWhiteSpace(campoObjetivo))
        {
            return false;
        }

        string operador = (ObtenerPropiedadStringIgnoreCase(cond, "operador") ?? "igual").Trim().ToLowerInvariant();
        string? esperado = ObtenerPropiedadStringIgnoreCase(cond, "valor");
        if (esperado is null && TryGetPropertyIgnoreCase(cond, "valor", out JsonElement valEl))
        {
            esperado = valEl.ValueKind switch
            {
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                JsonValueKind.Number => valEl.GetRawText(),
                _ => null
            };
        }

        result = new CondicionVisibilidad(campoObjetivo.Trim(), operador, esperado?.Trim() ?? string.Empty);
        return true;
    }

    private static bool EsCampoVisible(CampoMetadatos metadatos, Dictionary<string, JsonElement> respuestasDict)
    {
        if (metadatos.Condiciones.Count == 0) return true;

        foreach (CondicionVisibilidad cond in metadatos.Condiciones)
        {
            bool encontrado = respuestasDict.TryGetValue(cond.CampoObjetivo, out JsonElement actualEl);
            string actual = encontrado ? ExtraerValorComparable(actualEl) : string.Empty;
            bool cumple = cond.Operador switch
            {
                "igual" or "eq" or "==" or "equals" => string.Equals(actual, cond.ValorEsperado, StringComparison.OrdinalIgnoreCase),
                "diferente" or "neq" or "!=" or "not_equals" => !string.Equals(actual, cond.ValorEsperado, StringComparison.OrdinalIgnoreCase),
                "contiene" or "contains" => actual.Contains(cond.ValorEsperado, StringComparison.OrdinalIgnoreCase),
                "no_vacio" or "not_empty" => !string.IsNullOrWhiteSpace(actual),
                "vacio" or "empty" => string.IsNullOrWhiteSpace(actual),
                _ => true
            };

            if (!cumple) return false;
        }

        return true;
    }

    private static string ExtraerValorComparable(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.String => (el.GetString() ?? string.Empty).Trim(),
        JsonValueKind.Number => el.GetRawText(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        _ => string.Empty
    };

    private static bool TryGetPropertyIgnoreCase(JsonElement element, string propertyName, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty prop in element.EnumerateObject())
            {
                if (prop.Name.Equals(propertyName, StringComparison.OrdinalIgnoreCase))
                {
                    value = prop.Value;
                    return true;
                }
            }
        }
        value = default;
        return false;
    }

    private static string? ObtenerPropiedadStringIgnoreCase(JsonElement element, string propertyName)
    {
        if (TryGetPropertyIgnoreCase(element, propertyName, out JsonElement prop) && prop.ValueKind == JsonValueKind.String)
        {
            return prop.GetString();
        }
        return null;
    }

    private sealed record CondicionVisibilidad(string CampoObjetivo, string Operador, string ValorEsperado);

    private sealed class CampoMetadatos
    {
        public string Id { get; }
        public string Etiqueta { get; }
        public string Tipo { get; }
        public bool Obligatorio { get; }
        public bool PermiteValorManual { get; }
        public string RegexValidacion { get; }
        public List<string> Aliases { get; }
        public HashSet<string> OpcionesCatalogo { get; }
        public bool NoPersistible { get; }
        public List<CondicionVisibilidad> Condiciones { get; }

        public CampoMetadatos(
            string id,
            string etiqueta,
            string tipo,
            bool obligatorio,
            bool permiteValorManual,
            string regexValidacion,
            List<string> aliases,
            HashSet<string> opcionesCatalogo,
            bool noPersistible,
            List<CondicionVisibilidad> condiciones)
        {
            Id = id;
            Etiqueta = etiqueta;
            Tipo = tipo;
            Obligatorio = obligatorio;
            PermiteValorManual = permiteValorManual;
            RegexValidacion = regexValidacion;
            Aliases = aliases;
            OpcionesCatalogo = opcionesCatalogo;
            NoPersistible = noPersistible;
            Condiciones = condiciones;
        }
    }
}
