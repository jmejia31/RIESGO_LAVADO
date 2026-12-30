using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Features.MatricesRiesgos.Persistence;

namespace RL.API.Features.MatricesRiesgos.Application;

public sealed class DynamicEvaluationProjectionException(string message) : Exception(message);

/// <summary>
/// Pure deterministic mapper from a historical evaluation snapshot (VER_JSON, VER_HASH,
/// EVA_DATOS_JSON, EVA_CALCULOS_JSON) to a typed read-only DynamicEvaluationProjectionDto.
/// Supports the exact shape persisted by any dynamic form, never recalculates on GET,
/// never consults mutable live catalogs, and fails closed on hash or schema corruption.
/// </summary>
public sealed class DynamicEvaluationProjectionMapper
{
    public DynamicEvaluationProjectionDto Map(DynamicEvaluationSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        if (snapshot.EvaluationId <= 0 || snapshot.VersionId <= 0 || snapshot.FamilyId <= 0)
        {
            throw new DynamicEvaluationProjectionException(
                "La evaluación o su relación histórica de familia y versión es inconsistente.");
        }

        if (string.IsNullOrWhiteSpace(snapshot.VersionJson))
        {
            throw new DynamicEvaluationProjectionException(
                $"La definición histórica de la versión {snapshot.VersionId} está ausente o vacía.");
        }

        ValidateVersionHash(snapshot.VersionJson, snapshot.VersionHash, snapshot.VersionId);

        using JsonDocument versionDoc = ParseJsonObject(
            snapshot.VersionJson,
            $"La definición JSON de la versión {snapshot.VersionId} está dañada.");
        using JsonDocument dataDoc = ParseJsonObject(
            string.IsNullOrWhiteSpace(snapshot.EvaluationDataJson) ? "{}" : snapshot.EvaluationDataJson,
            $"Los datos JSON persistidos de la evaluación {snapshot.EvaluationId} están dañados.");
        using JsonDocument? calcDoc = string.IsNullOrWhiteSpace(snapshot.EvaluationCalcJson)
            ? null
            : ParseJsonObject(
                snapshot.EvaluationCalcJson,
                $"Los cálculos JSON persistidos de la evaluación {snapshot.EvaluationId} están dañados.");

        Dictionary<string, JsonElement> capturedByKey = ExtractRootProperties(dataDoc.RootElement);
        Dictionary<string, JsonElement> calculatedByKey = calcDoc is null
            ? new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase)
            : ExtractRootProperties(calcDoc.RootElement);
        JsonElement definitionRoot = versionDoc.RootElement;
        bool hasNestedDefinition = false;
        if (TryGetPropertyCI(versionDoc.RootElement, "definicionFormulario", out JsonElement nestedDef)
            && nestedDef.ValueKind == JsonValueKind.Object)
        {
            definitionRoot = nestedDef;
            hasNestedDefinition = true;
        }

        Dictionary<string, HistoricalCatalog> catalogsByCode = ExtractHistoricalCatalogs(
            versionDoc.RootElement,
            definitionRoot,
            hasNestedDefinition);

        if (!TryGetPropertyCI(definitionRoot, "secciones", out JsonElement seccionesEl)
            || seccionesEl.ValueKind != JsonValueKind.Array)
        {
            throw new DynamicEvaluationProjectionException(
                $"La definición histórica de la versión {snapshot.VersionId} no contiene una colección válida de secciones.");
        }

        var secciones = new List<DynamicEvaluationSectionDto>();
        int totalCampos = 0;
        int totalCamposVisibles = 0;
        int sectionIndex = 0;

        foreach (JsonElement secEl in seccionesEl.EnumerateArray())
        {
            sectionIndex++;
            if (secEl.ValueKind != JsonValueKind.Object)
            {
                throw new DynamicEvaluationProjectionException(
                    $"La sección #{sectionIndex} de la versión {snapshot.VersionId} tiene estructura inválida.");
            }

            string seccionId = ReadString(secEl, "id") ?? $"sec_{sectionIndex}";
            int secOrden = ReadInt(secEl, "orden") ?? sectionIndex;
            string secTitulo = TextoVisibleUtf8Normalizer.Normalizar(
                ReadString(secEl, "titulo") ?? ReadString(secEl, "nombre") ?? $"Sección {sectionIndex}");
            string? secDesc = ReadString(secEl, "descripcion");
            if (secDesc is not null)
            {
                secDesc = TextoVisibleUtf8Normalizer.Normalizar(secDesc);
            }

            int columnasPorFila = Math.Clamp(
                ReadInt(secEl, "columnasPorFila")
                ?? ReadInt(secEl, "columnas")
                ?? ReadInt(secEl, "columns")
                ?? 2,
                1,
                4);

            var campos = new List<DynamicEvaluationFieldDto>();
            if (TryGetPropertyCI(secEl, "campos", out JsonElement camposEl) && camposEl.ValueKind == JsonValueKind.Array)
            {
                int fieldIndex = 0;
                foreach (JsonElement campoEl in camposEl.EnumerateArray())
                {
                    fieldIndex++;
                    if (campoEl.ValueKind != JsonValueKind.Object)
                    {
                        throw new DynamicEvaluationProjectionException(
                            $"Un campo en la sección '{secTitulo}' de la versión {snapshot.VersionId} tiene estructura inválida.");
                    }

                    DynamicEvaluationFieldDto field = MapField(
                        campoEl,
                        fieldIndex,
                        columnasPorFila,
                        capturedByKey,
                        calculatedByKey,
                        catalogsByCode);
                    campos.Add(field);
                    totalCampos++;
                    if (field.Visible)
                    {
                        totalCamposVisibles++;
                    }
                }
            }

            campos.Sort((a, b) => a.Orden.CompareTo(b.Orden));
            secciones.Add(new DynamicEvaluationSectionDto(seccionId, secOrden, secTitulo, secDesc, campos)
            {
                ColumnasPorFila = columnasPorFila
            });
        }

        secciones.Sort((a, b) => a.Orden.CompareTo(b.Orden));

        Dictionary<string, object?> persistedCalculations = new(StringComparer.OrdinalIgnoreCase);
        foreach ((string key, JsonElement value) in calculatedByKey)
        {
            persistedCalculations[key] = ConvertJsonElement(value);
        }

        return new DynamicEvaluationProjectionDto(
            EvaluationId: snapshot.EvaluationId,
            RiskId: snapshot.RiskId,
            RiskCode: snapshot.RiskCode,
            RiskName: snapshot.RiskName,
            RiskDescription: snapshot.RiskDescription,
            FamilyId: snapshot.FamilyId,
            FamilyCode: snapshot.FamilyCode,
            FamilyName: snapshot.FamilyName,
            FamilyActive: snapshot.FamilyActive,
            FamilyArchived: snapshot.FamilyArchived,
            VersionId: snapshot.VersionId,
            VersionCode: snapshot.VersionCode,
            VersionNumber: snapshot.VersionNumber,
            VersionState: snapshot.VersionState,
            VersionHash: snapshot.VersionHash,
            VersionCurrent: snapshot.VersionCurrent,
            RegistradorId: snapshot.RegistradorId,
            RegistradorNombre: snapshot.RegistradorNombre,
            RegistradorEmail: snapshot.RegistradorEmail,
            Estado: snapshot.Estado,
            FechaRegistro: snapshot.FechaRegistro,
            VersionRow: snapshot.VersionRow,
            TotalSecciones: secciones.Count,
            TotalCampos: totalCampos,
            TotalCamposVisibles: totalCamposVisibles,
            Secciones: secciones,
            ResumenCalculosPersistidos: persistedCalculations,
            DatosComplementarios: new DynamicEvaluationComplementaryDto(
                snapshot.ControlesCount,
                snapshot.PlanesCount,
                snapshot.TieneProyeccionInstitucional))
        {
            Controles = snapshot.Controles
        };
    }

    public static string ComputeCanonicalSha256(string content)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(content));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public DynamicEvaluationProjectionDto ApplyCanonicalFields(
        DynamicEvaluationProjectionDto projection,
        IReadOnlyDictionary<long, DynamicCanonicalFieldValue> canonicalValues)
    {
        ArgumentNullException.ThrowIfNull(projection);
        ArgumentNullException.ThrowIfNull(canonicalValues);

        DynamicEvaluationSectionDto[] sections = projection.Secciones
            .Select(section => section with
            {
                Campos = section.Campos.Select(field =>
                    field.Visible && field.CampoCanonicoId is long id
                    && !(CampoCanonicoRegistry.TryGet(id, out CampoCanonicoRegistro? metadata)
                        && ((field.EsCalculado && string.Equals(metadata?.Modo, "CALCULATED", StringComparison.OrdinalIgnoreCase))
                            || (field.Estado == "VALUE"
                                && (string.Equals(metadata?.Modo, "INPUT", StringComparison.OrdinalIgnoreCase)
                                    || string.Equals(metadata?.Modo, "CONDITIONAL", StringComparison.OrdinalIgnoreCase)))))
                    && canonicalValues.TryGetValue(id, out DynamicCanonicalFieldValue? value)
                        ? field with
                        {
                            Valor = value.Value,
                            ValorVisible = ResolveCanonicalVisibleValue(field, value),
                            Estado = value.State,
                            Origen = value.Source
                        }
                        : field).ToArray()
            })
            .ToArray();

        return projection with { Secciones = sections };
    }

    private static string? ResolveCanonicalVisibleValue(DynamicEvaluationFieldDto field, DynamicCanonicalFieldValue value)
    {
        if (!string.Equals(value.Source, "MONITORING", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (value.Value is string text && !string.IsNullOrWhiteSpace(text))
        {
            string? catalogId = field.CampoCanonicoId switch
            {
                71 => "MONITORING_RISK_STATUS",
                72 or 75 or 78 => "MONITORING_CONTROL_STATUS",
                _ => null
            };
            if (catalogId is null) return text;

            string[] lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                System.Text.RegularExpressions.Match numbered = System.Text.RegularExpressions.Regex.Match(
                    line, @"^(\s*\d+\.\s+)(.+)$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
                if (numbered.Success)
                {
                    string rawPart = numbered.Groups[2].Value.Trim();
                    lines[i] = numbered.Groups[1].Value + MatricesRiesgosMonitoreoService.ResolverEtiquetaLecturaAutomonitoreo(catalogId, rawPart);
                }
                else
                {
                    lines[i] = MatricesRiesgosMonitoreoService.ResolverEtiquetaLecturaAutomonitoreo(catalogId, line);
                }
            }
            return string.Join("\n", lines);
        }

        if (value.Value is decimal or int or long or double)
        {
            decimal numeric = Convert.ToDecimal(value.Value, CultureInfo.InvariantCulture);
            return $"{Math.Round(numeric, 2, MidpointRounding.AwayFromZero).ToString("0.##", CultureInfo.InvariantCulture)} %";
        }

        return null;
    }

    private static void ValidateVersionHash(string versionJson, string expectedHash, long versionId)
    {
        if (string.IsNullOrWhiteSpace(expectedHash))
        {
            throw new DynamicEvaluationProjectionException(
                $"Inconsistencia de integridad (VER_HASH ausente) detectada en la versión histórica {versionId}.");
        }

        string computed = ComputeCanonicalSha256(versionJson);
        if (!string.Equals(computed, expectedHash.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw new DynamicEvaluationProjectionException(
                $"Inconsistencia de integridad (VER_HASH) detectada en la versión histórica {versionId}.");
        }
    }

    private static DynamicEvaluationFieldDto MapField(
        JsonElement campoEl,
        int fallbackOrder,
        int sectionColumns,
        Dictionary<string, JsonElement> capturedByKey,
        Dictionary<string, JsonElement> calculatedByKey,
        Dictionary<string, HistoricalCatalog> catalogsByCode)
    {
        int anchoColumnas = Math.Clamp(
            ReadInt(campoEl, "anchoColumnas")
            ?? ReadInt(campoEl, "ancho")
            ?? ReadInt(campoEl, "width")
            ?? 1,
            1,
            Math.Clamp(sectionColumns, 1, 4));
        string clave = ReadString(campoEl, "clave") ?? ReadString(campoEl, "key") ?? ReadString(campoEl, "id")
            ?? throw new DynamicEvaluationProjectionException("Un campo de la definición histórica carece de clave estable.");
        string campoId = ReadString(campoEl, "id") ?? clave;
        string etiquetaDeclarada = ReadString(campoEl, "etiqueta") ?? ReadString(campoEl, "label") ?? string.Empty;
        string tipo = (ReadString(campoEl, "tipo") ?? ReadString(campoEl, "type") ?? "texto").Trim().ToLowerInvariant();
        int orden = ReadInt(campoEl, "orden") ?? fallbackOrder;
        bool requerido = ReadBool(campoEl, "requerido") ?? ReadBool(campoEl, "obligatorio") ?? false;
        bool esCalculado = tipo == "formula"
            || (ReadBool(campoEl, "esCalculado") ?? false)
            || !string.IsNullOrWhiteSpace(ReadString(campoEl, "formula"))
            || !string.IsNullOrWhiteSpace(ReadString(campoEl, "formulaCodigo"));
        bool soloLectura = true;
        string cardinalidad = ResolveCardinality(campoEl, tipo);
        long? campoCanonicoId = ResolveCanonicalFieldId(campoEl, clave, campoId);
        string etiqueta = ResolveVisibleLabel(etiquetaDeclarada, clave, campoId, campoCanonicoId);
        bool esCampoCatalogoCanonico = !esCalculado
            && campoCanonicoId.HasValue
            && CampoCanonicoRegistry.TryGet(campoCanonicoId.Value, out CampoCanonicoRegistro? campoCanonico)
            && string.Equals(campoCanonico?.TipoDato, "CATALOG", StringComparison.OrdinalIgnoreCase);
        bool esPorcentajeCanonico = campoCanonicoId.HasValue
            && CampoCanonicoRegistry.TryGet(campoCanonicoId.Value, out CampoCanonicoRegistro? campoPct)
            && string.Equals(campoPct?.TipoDato, "PERCENTAGE", StringComparison.OrdinalIgnoreCase);
        string? catalogoCodigoDeclarado = ReadString(campoEl, "codigoCatalogo")
            ?? ReadString(campoEl, "catalogoCodigo")
            ?? ReadString(campoEl, "catalogo");

        bool visible = EvaluateVisibility(campoEl, capturedByKey, calculatedByKey);

        string origen = esCalculado ? "CALCULATED" : "CAPTURED";
        bool hasRawValue = false;
        JsonElement rawElement = default;

        if (esCalculado)
        {
            hasRawValue = TryLookupByStableKey(calculatedByKey, clave, campoId, out rawElement)
                || TryLookupByStableKey(capturedByKey, clave, campoId, out rawElement);
        }
        else
        {
            hasRawValue = TryLookupByStableKey(capturedByKey, clave, campoId, out rawElement);
        }

        (string? catalogoCodigo, HistoricalCatalog? catalog) = ResolveHistoricalCatalog(
            campoEl,
            tipo,
            campoCanonicoId,
            catalogoCodigoDeclarado,
            hasRawValue,
            rawElement,
            catalogsByCode);
        bool esEntradaTextoCanonica = esCampoCatalogoCanonico
            && (campoCanonicoId is 3 or 14)
            && tipo == "texto"
            && string.IsNullOrWhiteSpace(catalogoCodigo);
        bool esSeleccionCanonica = esCampoCatalogoCanonico && !esEntradaTextoCanonica;

        if (!visible)
        {
            return new DynamicEvaluationFieldDto(
                CampoId: campoId,
                Clave: clave,
                Etiqueta: etiqueta,
                CampoCanonicoId: campoCanonicoId,
                Tipo: tipo,
                Orden: orden,
                Requerido: requerido,
                EsCalculado: esCalculado,
                SoloLectura: soloLectura,
                Visible: false,
                Cardinalidad: cardinalidad,
                Origen: origen,
                Valor: null,
                ValorVisible: "No aplica",
                Estado: "NOT_APPLICABLE",
                CatalogoCodigo: catalog?.Codigo ?? catalogoCodigo,
                CatalogoRevisionId: catalog?.RevisionId,
                CatalogoNombre: catalog?.Nombre)
            {
                AnchoColumnas = anchoColumnas
            };
        }

        if (!hasRawValue)
        {
            string absentState = esCalculado ? "PENDING" : "NOT_CAPTURED";
            return new DynamicEvaluationFieldDto(
                CampoId: campoId,
                Clave: clave,
                Etiqueta: etiqueta,
                CampoCanonicoId: campoCanonicoId,
                Tipo: tipo,
                Orden: orden,
                Requerido: requerido,
                EsCalculado: esCalculado,
                SoloLectura: soloLectura,
                Visible: true,
                Cardinalidad: cardinalidad,
                Origen: origen,
                Valor: null,
                ValorVisible: null,
                Estado: absentState,
                CatalogoCodigo: catalog?.Codigo ?? catalogoCodigo,
                CatalogoRevisionId: catalog?.RevisionId,
                CatalogoNombre: catalog?.Nombre)
            {
                AnchoColumnas = anchoColumnas
            };
        }

        (object? typedValue, string? displayValue, string state) = ResolveValueAndState(
            rawElement,
            tipo,
            catalog,
            catalogoCodigo,
            campoEl,
            esSeleccionCanonica,
            esCalculado,
            esPorcentajeCanonico);

        return new DynamicEvaluationFieldDto(
            CampoId: campoId,
            Clave: clave,
            Etiqueta: etiqueta,
            CampoCanonicoId: campoCanonicoId,
            Tipo: tipo,
            Orden: orden,
            Requerido: requerido,
            EsCalculado: esCalculado,
            SoloLectura: soloLectura,
            Visible: true,
            Cardinalidad: cardinalidad,
            Origen: origen,
            Valor: typedValue,
            ValorVisible: displayValue,
            Estado: state,
            CatalogoCodigo: catalog?.Codigo ?? catalogoCodigo,
            CatalogoRevisionId: catalog?.RevisionId,
            CatalogoNombre: catalog?.Nombre)
        {
            AnchoColumnas = anchoColumnas
        };
    }

    private static string FormatNumericDisplay(object numeric, bool esPorcentajeCanonico)
    {
        decimal value = Convert.ToDecimal(numeric, CultureInfo.InvariantCulture);
        if (esPorcentajeCanonico && Math.Abs(value) <= 1m)
        {
            decimal pct = Math.Round(value * 100m, 2, MidpointRounding.AwayFromZero);
            return $"{pct.ToString("0.##", CultureInfo.InvariantCulture)} %";
        }

        decimal rounded = Math.Round(value, 6, MidpointRounding.AwayFromZero);
        if (Math.Abs(value - rounded) < 0.0000000001m)
        {
            return rounded.ToString("0.######", CultureInfo.InvariantCulture);
        }

        return Convert.ToString(numeric, CultureInfo.InvariantCulture) ?? "0";
    }

    private static string ResolveVisibleLabel(string declaredLabel, string stableKey, string fieldId, long? canonicalFieldId)
    {
        string normalizedLabel = TextoVisibleUtf8Normalizer.Normalizar(declaredLabel.Trim());
        if (!string.IsNullOrWhiteSpace(normalizedLabel)
            && !string.Equals(normalizedLabel, stableKey, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(normalizedLabel, fieldId, StringComparison.OrdinalIgnoreCase))
        {
            return normalizedLabel;
        }

        if (canonicalFieldId is long id && CampoCanonicoRegistry.TryGet(id, out CampoCanonicoRegistro? canonical)
            && !string.IsNullOrWhiteSpace(canonical?.Etiqueta))
        {
            return TextoVisibleUtf8Normalizer.Normalizar(canonical.Etiqueta.Trim());
        }

        return "Campo sin etiqueta visible";
    }

    private const string UnknownCatalogLabel = "Etiqueta no disponible";

    private static (object? TypedValue, string? DisplayValue, string State) ResolveValueAndState(
        JsonElement raw,
        string tipo,
        HistoricalCatalog? catalog,
        string? catalogoCodigo,
        JsonElement campoEl,
        bool esSeleccionCanonica,
        bool esCalculado = false,
        bool esPorcentajeCanonico = false)
    {
        bool isSelectionField = !esCalculado && (esSeleccionCanonica || IsSelectionField(tipo, catalog, catalogoCodigo, campoEl));

        switch (raw.ValueKind)
        {
            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                return (null, null, "NULL");

            case JsonValueKind.False:
                return (false, "No", "VALUE");

            case JsonValueKind.True:
                return (true, "Sí", "VALUE");

            case JsonValueKind.Number:
            {
                object numeric = raw.TryGetInt64(out long l)
                    ? l
                    : raw.TryGetDecimal(out decimal d) ? d : raw.GetDouble();
                string rawText = FormatNumericDisplay(numeric, esPorcentajeCanonico);
                string? label = esCalculado ? null : ResolveCatalogLabel(Convert.ToString(numeric, CultureInfo.InvariantCulture) ?? "0", catalog, campoEl);
                string display = label ?? (isSelectionField ? UnknownCatalogLabel : rawText);
                return (numeric, display, "VALUE");
            }

            case JsonValueKind.String:
            {
                string text = raw.GetString() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(text))
                {
                    return (text, string.Empty, "EMPTY");
                }

                string normalized = TextoVisibleUtf8Normalizer.Normalizar(text);
                string trimmed = normalized.Trim();
                if (tipo == "booleano" || tipo == "boolean" || tipo == "checkbox")
                {
                    if (string.Equals(trimmed, "true", StringComparison.OrdinalIgnoreCase))
                    {
                        return (true, "Sí", "VALUE");
                    }

                    if (string.Equals(trimmed, "false", StringComparison.OrdinalIgnoreCase))
                    {
                        return (false, "No", "VALUE");
                    }
                }

                if (IsCaptureDateField(tipo) && TryFormatCaptureDate(trimmed, out string formattedDate))
                {
                    return (normalized, formattedDate, "VALUE");
                }

                string? label = ResolveCatalogLabel(trimmed, catalog, campoEl);
                string display = label ?? (isSelectionField ? UnknownCatalogLabel : normalized);
                return (normalized, display, "VALUE");
            }

            case JsonValueKind.Array:
            {
                var items = new List<object?>();
                var labels = new List<string>();
                foreach (JsonElement item in raw.EnumerateArray())
                {
                    object? converted = ConvertJsonElement(item);
                    items.Add(converted);
                    if (converted is string s && !string.IsNullOrWhiteSpace(s))
                    {
                        string trimmedItem = TextoVisibleUtf8Normalizer.Normalizar(s).Trim();
                        string? itemLabel = ResolveCatalogLabel(trimmedItem, catalog, campoEl);
                        labels.Add(itemLabel ?? (isSelectionField ? UnknownCatalogLabel : trimmedItem));
                    }
                    else if (converted is not null)
                    {
                        string str = Convert.ToString(converted, CultureInfo.InvariantCulture) ?? string.Empty;
                        string? itemLabel = ResolveCatalogLabel(str, catalog, campoEl);
                        labels.Add(itemLabel ?? (isSelectionField ? UnknownCatalogLabel : str));
                    }
                }

                if (items.Count == 0)
                {
                    return (items, string.Empty, "EMPTY");
                }

                return (items, string.Join(", ", labels), "VALUE");
            }

            case JsonValueKind.Object:
            {
                object? converted = ConvertJsonElement(raw);
                string serialized = raw.GetRawText();
                return (converted, serialized, serialized == "{}" ? "EMPTY" : "VALUE");
            }

            default:
                return (null, null, "NULL");
        }
    }

    private static bool IsCaptureDateField(string tipo) => tipo is "fecha" or "date";

    internal static bool TryParseCaptureDateOnly(string rawText, out DateOnly dateOnly)
    {
        dateOnly = default;
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return false;
        }

        string trimmed = rawText.Trim();
        if (DateOnly.TryParseExact(
            trimmed,
            ["yyyy-MM-dd", "dd/MM/yyyy"],
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out dateOnly))
        {
            return true;
        }

        if (trimmed.Length >= 10
            && trimmed[4] == '-'
            && trimmed[7] == '-'
            && (trimmed.Length == 10 || trimmed[10] is 'T' or ' ')
            && DateOnly.TryParseExact(
                trimmed[..10],
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out dateOnly))
        {
            return true;
        }

        return false;
    }

    private static bool TryFormatCaptureDate(string rawText, out string formattedDate)
    {
        if (TryParseCaptureDateOnly(rawText, out DateOnly dateOnly))
        {
            formattedDate = dateOnly.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            return true;
        }

        formattedDate = string.Empty;
        return false;
    }

    private static bool IsSelectionField(
        string tipo,
        HistoricalCatalog? catalog,
        string? catalogoCodigo,
        JsonElement campoEl)
    {
        if (catalog is not null || !string.IsNullOrWhiteSpace(catalogoCodigo))
        {
            return true;
        }

        if ((TryGetPropertyCI(campoEl, "opciones", out JsonElement opcionesEl)
                && opcionesEl.ValueKind == JsonValueKind.Array
                && opcionesEl.GetArrayLength() > 0)
            || (TryGetPropertyCI(campoEl, "elementos", out JsonElement elementosEl)
                && elementosEl.ValueKind == JsonValueKind.Array
                && elementosEl.GetArrayLength() > 0))
        {
            return true;
        }

        return tipo is "select" or "selector-catalogo" or "catalogo" or "catálogo" or "dropdown"
            or "radio" or "opciones" or "multiselect" or "catalogo-multiple" or "catálogo-multiple"
            or "multi-select" or "seleccion_multiple" or "checkbox_group";
    }

    private static string? ResolveCatalogLabel(string code, HistoricalCatalog? catalog, JsonElement campoEl)
    {
        if (catalog is not null && catalog.LabelsByCode.TryGetValue(code, out string? catLabel))
        {
            return catLabel;
        }
        if (catalog is not null)
        {
            string? alreadyVisibleLabel = catalog.LabelsByCode.Values.FirstOrDefault(label =>
                string.Equals(label, code, StringComparison.OrdinalIgnoreCase));
            if (alreadyVisibleLabel is not null)
            {
                return alreadyVisibleLabel;
            }
        }

        foreach (string arrayProp in new[] { "opciones", "elementos" })
        {
            if (!TryGetPropertyCI(campoEl, arrayProp, out JsonElement opcionesEl) || opcionesEl.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (JsonElement opt in opcionesEl.EnumerateArray())
            {
                if (opt.ValueKind == JsonValueKind.String)
                {
                    string? rawOption = opt.GetString();
                    if (!string.IsNullOrWhiteSpace(rawOption))
                    {
                        string normalizedOption = TextoVisibleUtf8Normalizer.Normalizar(rawOption.Trim());
                        if (string.Equals(normalizedOption, code, StringComparison.OrdinalIgnoreCase)
                            || string.Equals(rawOption.Trim(), code, StringComparison.OrdinalIgnoreCase))
                        {
                            return normalizedOption;
                        }
                    }

                    continue;
                }

                if (opt.ValueKind != JsonValueKind.Object) continue;
                (string? itemCode, string? itemLabel) = ExtractOptionCodeAndLabel(opt);
                if (!string.IsNullOrWhiteSpace(itemCode)
                    && string.Equals(itemCode.Trim(), code, StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(itemLabel))
                {
                    return TextoVisibleUtf8Normalizer.Normalizar(itemLabel);
                }
            }
        }

        return null;
    }

    private static (string? Code, string? Label) ExtractOptionCodeAndLabel(JsonElement item)
    {
        string? explicitCode = ReadString(item, "codigo") ?? ReadString(item, "clave");
        if (!string.IsNullOrWhiteSpace(explicitCode))
        {
            string? labelFromCode = ReadString(item, "etiquetaVisible")
                ?? ReadString(item, "valorVisible")
                ?? ReadString(item, "etiqueta")
                ?? ReadString(item, "nombre")
                ?? ReadString(item, "valor")
                ?? ReadString(item, "label")
                ?? ReadString(item, "texto")
                ?? ReadString(item, "descripcion");
            return (explicitCode, labelFromCode);
        }

        string? fallbackCode = ReadString(item, "valor")
            ?? ReadString(item, "value")
            ?? ReadLong(item, "id")?.ToString(CultureInfo.InvariantCulture);
        string? fallbackLabel = ReadString(item, "etiquetaVisible")
            ?? ReadString(item, "valorVisible")
            ?? ReadString(item, "etiqueta")
            ?? ReadString(item, "nombre")
            ?? ReadString(item, "label")
            ?? ReadString(item, "texto")
            ?? ReadString(item, "descripcion");
        return (fallbackCode, fallbackLabel);
    }

    private static long? ResolveCanonicalFieldId(JsonElement campoEl, string clave, string campoId)
    {
        long? declaredId = ReadLong(campoEl, "campoCanonicoId");
        if (declaredId.HasValue && CampoCanonicoRegistry.TryGet(declaredId.Value, out _))
        {
            return declaredId;
        }

        string[] keys = [clave, campoId];
        long[] matches = CampoCanonicoRegistry.Todos
            .Where(campo => keys.Any(key =>
                key.Equals(campo.ClaveActual, StringComparison.OrdinalIgnoreCase)
                || key.Equals(campo.ClaveCanonica, StringComparison.OrdinalIgnoreCase)
                || key.Equals(campo.ClaveBuilder, StringComparison.OrdinalIgnoreCase)))
            .Select(campo => campo.Id)
            .Distinct()
            .ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    private static (string? Codigo, HistoricalCatalog? Catalogo) ResolveHistoricalCatalog(
        JsonElement campoEl,
        string tipo,
        long? campoCanonicoId,
        string? catalogoCodigoDeclarado,
        bool hasRawValue,
        JsonElement rawValue,
        Dictionary<string, HistoricalCatalog> catalogsByCode)
    {
        if (!string.IsNullOrWhiteSpace(catalogoCodigoDeclarado))
        {
            string codigoDeclarado = catalogoCodigoDeclarado.Trim();
            catalogsByCode.TryGetValue(codigoDeclarado, out HistoricalCatalog? catalogoDeclarado);
            return (codigoDeclarado, catalogoDeclarado);
        }

        if (!campoCanonicoId.HasValue)
        {
            return (null, null);
        }

        HistoricalCatalog[] compatibles = catalogsByCode.Values
            .Where(catalogo => MatrizRiesgosCatalogoCanonico.EsCatalogoCompatibleConCampo(campoCanonicoId.Value, catalogo.Codigo))
            .ToArray();
        HistoricalCatalog[] coincidentes = hasRawValue
            ? compatibles.Where(catalogo => CatalogContainsPersistedValue(catalogo, rawValue)).ToArray()
            : Array.Empty<HistoricalCatalog>();
        if (coincidentes.Length == 1)
        {
            return (coincidentes[0].Codigo, coincidentes[0]);
        }

        bool selectionDeclared = IsSelectionField(tipo, null, null, campoEl);
        if (selectionDeclared && compatibles.Length == 1)
        {
            return (compatibles[0].Codigo, compatibles[0]);
        }

        return (null, null);
    }

    private static bool CatalogContainsPersistedValue(HistoricalCatalog catalog, JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Array)
        {
            return value.EnumerateArray().Any(item => CatalogContainsPersistedValue(catalog, item));
        }

        string? candidate = value.ValueKind switch
        {
            JsonValueKind.String => TextoVisibleUtf8Normalizer.Normalizar(value.GetString() ?? string.Empty).Trim(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null
        };
        return !string.IsNullOrWhiteSpace(candidate)
            && (catalog.LabelsByCode.ContainsKey(candidate)
                || catalog.LabelsByCode.Values.Any(label => string.Equals(label, candidate, StringComparison.OrdinalIgnoreCase)));
    }

    private static bool EvaluateVisibility(
        JsonElement campoEl,
        Dictionary<string, JsonElement> capturedByKey,
        Dictionary<string, JsonElement> calculatedByKey)
    {
        if (TryGetPropertyCI(campoEl, "condiciones", out JsonElement condsEl) && condsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement cond in condsEl.EnumerateArray())
            {
                if (cond.ValueKind != JsonValueKind.Object) continue;
                if (!EvaluateSingleCondition(cond, capturedByKey, calculatedByKey))
                {
                    return false;
                }
            }
        }

        if (TryGetPropertyCI(campoEl, "mostrarSi", out JsonElement showIfEl) && showIfEl.ValueKind == JsonValueKind.Object)
        {
            return EvaluateSingleCondition(showIfEl, capturedByKey, calculatedByKey);
        }

        return true;
    }

    private static bool EvaluateSingleCondition(
        JsonElement cond,
        Dictionary<string, JsonElement> capturedByKey,
        Dictionary<string, JsonElement> calculatedByKey)
    {
        string? targetKey = ReadString(cond, "campo") ?? ReadString(cond, "campoClave") ?? ReadString(cond, "clave");
        if (string.IsNullOrWhiteSpace(targetKey))
        {
            return true;
        }

        string op = (ReadString(cond, "operador") ?? "igual").Trim().ToLowerInvariant();
        string? expected = ReadString(cond, "valor");
        if (expected is null && TryGetPropertyCI(cond, "valor", out JsonElement valEl))
        {
            expected = valEl.ValueKind switch
            {
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                JsonValueKind.Number => valEl.GetRawText(),
                _ => null
            };
        }

        bool found = TryLookupByStableKey(capturedByKey, targetKey, targetKey, out JsonElement actualEl)
            || TryLookupByStableKey(calculatedByKey, targetKey, targetKey, out actualEl);

        string actual = found ? ExtractComparableString(actualEl) : string.Empty;
        string exp = expected?.Trim() ?? string.Empty;

        return op switch
        {
            "igual" or "eq" or "==" or "equals" => string.Equals(actual, exp, StringComparison.OrdinalIgnoreCase),
            "diferente" or "neq" or "!=" or "not_equals" => !string.Equals(actual, exp, StringComparison.OrdinalIgnoreCase),
            "contiene" or "contains" => actual.Contains(exp, StringComparison.OrdinalIgnoreCase),
            "no_vacio" or "not_empty" => !string.IsNullOrWhiteSpace(actual),
            "vacio" or "empty" => string.IsNullOrWhiteSpace(actual),
            _ => true
        };
    }

    private static string ExtractComparableString(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.String => (el.GetString() ?? string.Empty).Trim(),
        JsonValueKind.Number => el.GetRawText(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        _ => string.Empty
    };

    private static bool TryLookupByStableKey(
        Dictionary<string, JsonElement> source,
        string clave,
        string campoId,
        out JsonElement element)
    {
        if (source.TryGetValue(clave, out element))
        {
            return true;
        }

        if (!string.Equals(campoId, clave, StringComparison.OrdinalIgnoreCase)
            && source.TryGetValue(campoId, out element))
        {
            return true;
        }

        element = default;
        return false;
    }

    private static string ResolveCardinality(JsonElement campoEl, string tipo)
    {
        if (ReadBool(campoEl, "multiple") == true
            || tipo is "multiselect" or "catalogo-multiple" or "catálogo-multiple" or "multi-select"
                or "seleccion_multiple" or "checkbox_group" or "lista")
        {
            return "MULTIPLE";
        }

        if (tipo is "tabla" or "coleccion" or "repetidor" or "collection")
        {
            return "COLLECTION";
        }

        return "SCALAR";
    }

    private static Dictionary<string, HistoricalCatalog> ExtractHistoricalCatalogs(
        JsonElement versionRoot,
        JsonElement definitionRoot,
        bool hasNestedDefinition)
    {
        var result = new Dictionary<string, HistoricalCatalog>(StringComparer.OrdinalIgnoreCase);
        ExtractHistoricalCatalogsFromContainer(versionRoot, result);
        if (hasNestedDefinition)
        {
            ExtractHistoricalCatalogsFromContainer(definitionRoot, result);
        }

        return result;
    }

    private static void ExtractHistoricalCatalogsFromContainer(
        JsonElement container,
        Dictionary<string, HistoricalCatalog> target)
    {
        if (!TryGetPropertyCI(container, "catalogos", out JsonElement catalogsEl))
        {
            return;
        }

        if (catalogsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement catEl in catalogsEl.EnumerateArray())
            {
                if (catEl.ValueKind != JsonValueKind.Object) continue;
                string? codigo = ReadString(catEl, "codigo") ?? ReadString(catEl, "clave");
                if (string.IsNullOrWhiteSpace(codigo)) continue;
                target[codigo.Trim()] = ParseHistoricalCatalog(codigo.Trim(), catEl);
            }
        }
        else if (catalogsEl.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty prop in catalogsEl.EnumerateObject())
            {
                if (prop.Value.ValueKind != JsonValueKind.Object) continue;
                string? codigo = ReadString(prop.Value, "codigo") ?? ReadString(prop.Value, "clave") ?? prop.Name;
                if (string.IsNullOrWhiteSpace(codigo)) continue;
                target[codigo.Trim()] = ParseHistoricalCatalog(codigo.Trim(), prop.Value);
            }
        }
    }

    private static HistoricalCatalog ParseHistoricalCatalog(string codigo, JsonElement catEl)
    {
        string? nombre = ReadString(catEl, "nombre");
        if (nombre is not null)
        {
            nombre = TextoVisibleUtf8Normalizer.Normalizar(nombre);
        }

        long? revId = ReadLong(catEl, "revisionId") ?? ReadLong(catEl, "catRevisionId");
        var labels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        JsonElement itemsEl = default;
        bool hasItems = (TryGetPropertyCI(catEl, "elementos", out itemsEl) && itemsEl.ValueKind == JsonValueKind.Array)
            || (TryGetPropertyCI(catEl, "opciones", out itemsEl) && itemsEl.ValueKind == JsonValueKind.Array);

        if (hasItems)
        {
            foreach (JsonElement item in itemsEl.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    string? rawItem = item.GetString();
                    if (!string.IsNullOrWhiteSpace(rawItem))
                    {
                        string normalizedItem = TextoVisibleUtf8Normalizer.Normalizar(rawItem.Trim());
                        labels[rawItem.Trim()] = normalizedItem;
                        labels[normalizedItem] = normalizedItem;
                    }

                    continue;
                }

                if (item.ValueKind != JsonValueKind.Object) continue;
                (string? itemCode, string? itemLabel) = ExtractOptionCodeAndLabel(item);
                if (!string.IsNullOrWhiteSpace(itemCode) && !string.IsNullOrWhiteSpace(itemLabel))
                {
                    labels[itemCode.Trim()] = TextoVisibleUtf8Normalizer.Normalizar(itemLabel);
                }
            }
        }

        return new HistoricalCatalog(codigo, nombre, revId, labels);
    }

    private static Dictionary<string, JsonElement> ExtractRootProperties(JsonElement root)
    {
        var map = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        if (root.ValueKind != JsonValueKind.Object)
        {
            return map;
        }

        foreach (JsonProperty prop in root.EnumerateObject())
        {
            map[prop.Name] = prop.Value;
        }

        return map;
    }

    private static object? ConvertJsonElement(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Number => el.TryGetInt64(out long l) ? l : el.TryGetDecimal(out decimal d) ? d : el.GetDouble(),
        JsonValueKind.String => TextoVisibleUtf8Normalizer.Normalizar(el.GetString() ?? string.Empty),
        JsonValueKind.Array => el.EnumerateArray().Select(ConvertJsonElement).ToArray(),
        JsonValueKind.Object => el.EnumerateObject().ToDictionary(p => p.Name, p => ConvertJsonElement(p.Value)),
        _ => null
    };

    private static JsonDocument ParseJsonObject(string json, string errorMessage)
    {
        try
        {
            JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                doc.Dispose();
                throw new DynamicEvaluationProjectionException(errorMessage);
            }

            return doc;
        }
        catch (JsonException)
        {
            throw new DynamicEvaluationProjectionException(errorMessage);
        }
    }

    private static bool TryGetPropertyCI(JsonElement obj, string name, out JsonElement value)
    {
        if (obj.ValueKind == JsonValueKind.Object)
        {
            if (obj.TryGetProperty(name, out value))
            {
                return true;
            }

            foreach (JsonProperty prop in obj.EnumerateObject())
            {
                if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = prop.Value;
                    return true;
                }
            }
        }

        value = default;
        return false;
    }

    private static string? ReadString(JsonElement obj, string name)
    {
        if (!TryGetPropertyCI(obj, name, out JsonElement val))
        {
            return null;
        }

        return val.ValueKind switch
        {
            JsonValueKind.String => val.GetString(),
            JsonValueKind.Number => val.GetRawText(),
            _ => null
        };
    }

    private static int? ReadInt(JsonElement obj, string name)
    {
        if (!TryGetPropertyCI(obj, name, out JsonElement val))
        {
            return null;
        }

        if (val.ValueKind == JsonValueKind.Number && val.TryGetInt32(out int parsed))
        {
            return parsed;
        }

        if (val.ValueKind == JsonValueKind.String && int.TryParse(val.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int fromStr))
        {
            return fromStr;
        }

        return null;
    }

    private static long? ReadLong(JsonElement obj, string name)
    {
        if (!TryGetPropertyCI(obj, name, out JsonElement val))
        {
            return null;
        }

        if (val.ValueKind == JsonValueKind.Number && val.TryGetInt64(out long parsed))
        {
            return parsed;
        }

        if (val.ValueKind == JsonValueKind.String && long.TryParse(val.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long fromStr))
        {
            return fromStr;
        }

        return null;
    }

    private static bool? ReadBool(JsonElement obj, string name)
    {
        if (!TryGetPropertyCI(obj, name, out JsonElement val))
        {
            return null;
        }

        return val.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null
        };
    }

    private sealed record HistoricalCatalog(
        string Codigo,
        string? Nombre,
        long? RevisionId,
        Dictionary<string, string> LabelsByCode);
}
