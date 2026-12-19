using System;
using System.Collections.Generic;
using System.Globalization;
using RL.API.Features.MatricesRiesgos.Contracts;

namespace RL.API.Features.MatricesRiesgos.Domain;

public sealed record ConsultaEvaluacionesConsolidadasNormalizada(
    int Pagina,
    int RegistrosPorPagina,
    string Modo,
    long? FamiliaId,
    long? VersionId,
    long? RiesgoId,
    long? RegistradorId,
    DateTime? FechaRegistroDesdeInclusiva,
    DateTime? FechaRegistroHastaExclusiva,
    string? Estado,
    string? Buscar,
    string ModoRegistrador,
    string OrdenarPor,
    string Orden,
    bool IncluirOpciones);

public static class ConsultaEvaluacionesConsolidadasNormalizer
{
    public const string ModoPredeterminada = "PREDETERMINADA";
    public const string ModoFamilia = "FAMILIA";
    public const string ModoTodasAutorizadas = "TODAS_AUTORIZADAS";
    public const string ModoRegistradorTodosEnAlcance = "TODOS_EN_ALCANCE";
    public const string ModoRegistradorPropios = "PROPIOS";
    public const string ModoRegistradorEspecifico = "ESPECIFICO";
    public const int MaxRegistrosPorPagina = 200;
    public const int MaxBuscarLength = 200;

    private static readonly HashSet<string> EstadosPermitidos = new(StringComparer.OrdinalIgnoreCase)
    {
        "BORRADOR",
        "EN_REVISION",
        "OBSERVADA",
        "APROBADA",
        "RECHAZADA",
        "CERRADA"
    };

    private static readonly Dictionary<string, string> OrdenPermitido = new(StringComparer.OrdinalIgnoreCase)
    {
        ["id"] = "id",
        ["evaid"] = "id",
        ["codigo"] = "codigo",
        ["riesgo"] = "codigo",
        ["familia"] = "familia",
        ["version"] = "version",
        ["registrador"] = "registrador",
        ["estado"] = "estado",
        ["vri"] = "vri",
        ["vrr"] = "vrr",
        ["nivelresidual"] = "nivelresidual",
        ["fecha"] = "fecharegistro",
        ["fecharegistro"] = "fecharegistro"
    };

    public static bool TryNormalizar(
        ConsultaEvaluacionesConsolidadasDto? filtro,
        out ConsultaEvaluacionesConsolidadasNormalizada? normalizada,
        out string? error)
    {
        normalizada = null;
        error = null;

        ConsultaEvaluacionesConsolidadasDto input = filtro ?? new ConsultaEvaluacionesConsolidadasDto();

        if (input.Pagina < 1)
        {
            error = "El número de página debe ser mayor o igual a 1.";
            return false;
        }

        if (input.RegistrosPorPagina < 1 || input.RegistrosPorPagina > MaxRegistrosPorPagina)
        {
            error = $"El tamaño de página debe estar entre 1 y {MaxRegistrosPorPagina}.";
            return false;
        }

        string modoRaw = string.IsNullOrWhiteSpace(input.Modo)
            ? ModoPredeterminada
            : input.Modo.Trim().ToUpperInvariant();

        if (modoRaw != ModoPredeterminada
            && modoRaw != ModoFamilia
            && modoRaw != ModoTodasAutorizadas)
        {
            error = "El modo de consulta no es válido. Valores permitidos: PREDETERMINADA, FAMILIA, TODAS_AUTORIZADAS.";
            return false;
        }

        if (input.FamiliaId.HasValue && input.FamiliaId.Value <= 0)
        {
            error = "El identificador de familia debe ser un número positivo.";
            return false;
        }

        if (input.VersionId.HasValue && input.VersionId.Value <= 0)
        {
            error = "El identificador de versión debe ser un número positivo.";
            return false;
        }

        if (input.RiesgoId.HasValue && input.RiesgoId.Value <= 0)
        {
            error = "El identificador de riesgo debe ser un número positivo.";
            return false;
        }

        if (input.RegistradorId.HasValue && input.RegistradorId.Value <= 0)
        {
            error = "El identificador de registrador debe ser un número positivo.";
            return false;
        }

        string modoRegistrador = string.IsNullOrWhiteSpace(input.ModoRegistrador)
            ? (input.RegistradorId.HasValue ? ModoRegistradorEspecifico : ModoRegistradorTodosEnAlcance)
            : input.ModoRegistrador.Trim().ToUpperInvariant();

        if (modoRegistrador != ModoRegistradorTodosEnAlcance
            && modoRegistrador != ModoRegistradorPropios
            && modoRegistrador != ModoRegistradorEspecifico)
        {
            error = "El modo de registrador no es válido. Valores permitidos: TODOS_EN_ALCANCE, PROPIOS, ESPECIFICO.";
            return false;
        }

        if (modoRegistrador == ModoRegistradorTodosEnAlcance && input.RegistradorId.HasValue)
        {
            error = "No especifique registradorId cuando el modo de registrador es TODOS_EN_ALCANCE.";
            return false;
        }

        if (modoRegistrador != ModoRegistradorTodosEnAlcance && !input.RegistradorId.HasValue)
        {
            error = modoRegistrador == ModoRegistradorPropios
                ? "La identidad autenticada debe resolver el registrador del modo PROPIOS."
                : "Debe especificar registradorId cuando el modo de registrador es ESPECIFICO.";
            return false;
        }

        if (modoRaw == ModoPredeterminada && input.FamiliaId.HasValue)
        {
            error = "No especifique familiaId cuando el modo de consulta es PREDETERMINADA.";
            return false;
        }

        if (modoRaw == ModoFamilia && !input.FamiliaId.HasValue)
        {
            error = "Debe especificar familiaId cuando el modo de consulta es FAMILIA.";
            return false;
        }

        if (modoRaw == ModoTodasAutorizadas && (input.FamiliaId.HasValue || input.VersionId.HasValue))
        {
            error = "No combine familiaId o versionId con el modo TODAS_AUTORIZADAS.";
            return false;
        }

        DateTime? fechaDesde = null;
        if (!string.IsNullOrWhiteSpace(input.FechaRegistroDesde))
        {
            if (!TryParseFechaCalendario(input.FechaRegistroDesde, out DateTime parsedDesde))
            {
                error = "La fecha inicial de registro no es válida. Utilice el formato YYYY-MM-DD.";
                return false;
            }

            fechaDesde = parsedDesde;
        }

        DateTime? fechaHastaInclusiva = null;
        if (!string.IsNullOrWhiteSpace(input.FechaRegistroHasta))
        {
            if (!TryParseFechaCalendario(input.FechaRegistroHasta, out DateTime parsedHasta))
            {
                error = "La fecha final de registro no es válida. Utilice el formato YYYY-MM-DD.";
                return false;
            }

            fechaHastaInclusiva = parsedHasta;
        }

        if (fechaDesde.HasValue && fechaHastaInclusiva.HasValue && fechaDesde.Value > fechaHastaInclusiva.Value)
        {
            error = "El rango de fechas de registro es inválido: la fecha inicial no puede ser posterior a la fecha final.";
            return false;
        }

        DateTime? fechaHastaExclusiva = fechaHastaInclusiva.HasValue
            ? DateTime.SpecifyKind(fechaHastaInclusiva.Value.AddDays(1), DateTimeKind.Unspecified)
            : null;

        string? estado = null;
        if (!string.IsNullOrWhiteSpace(input.Estado))
        {
            string estadoNorm = input.Estado.Trim().ToUpperInvariant();
            if (!EstadosPermitidos.Contains(estadoNorm))
            {
                error = "El estado de evaluación especificado no es válido.";
                return false;
            }

            estado = estadoNorm;
        }

        string? buscar = null;
        if (!string.IsNullOrWhiteSpace(input.Buscar))
        {
            buscar = input.Buscar.Trim();
            if (buscar.Length > MaxBuscarLength)
            {
                error = $"El criterio de búsqueda no puede exceder {MaxBuscarLength} caracteres.";
                return false;
            }
        }

        string ordenarPorRaw = string.IsNullOrWhiteSpace(input.OrdenarPor)
            ? "fecharegistro"
            : input.OrdenarPor.Trim();
        if (!OrdenPermitido.TryGetValue(ordenarPorRaw, out string? ordenarPor))
        {
            error = "El criterio de ordenamiento especificado no es válido.";
            return false;
        }

        string ordenRaw = string.IsNullOrWhiteSpace(input.Orden)
            ? "desc"
            : input.Orden.Trim().ToLowerInvariant();
        if (ordenRaw != "asc" && ordenRaw != "desc")
        {
            error = "La dirección de ordenamiento debe ser 'asc' o 'desc'.";
            return false;
        }

        normalizada = new ConsultaEvaluacionesConsolidadasNormalizada(
            input.Pagina,
            input.RegistrosPorPagina,
            modoRaw,
            input.FamiliaId,
            input.VersionId,
            input.RiesgoId,
            input.RegistradorId,
            fechaDesde,
            fechaHastaExclusiva,
            estado,
            buscar,
            modoRegistrador,
            ordenarPor,
            ordenRaw,
            input.IncluirOpciones);
        return true;
    }

    /// <summary>
    /// Convierte una fecha calendario institucional YYYY-MM-DD (America/Tegucigalpa, UTC-6 sin DST)
    /// en un inicio de día Unspecified (00:00:00) para comparar contra Oracle DATE (EVA_FECHA_REGISTRO)
    /// sin aplicar doble desplazamiento de zona horaria.
    /// </summary>
    public static bool TryParseFechaCalendario(string valor, out DateTime inicioDia)
    {
        inicioDia = default;
        string trimmed = valor.Trim();
        if (trimmed.Length != 10)
        {
            return false;
        }

        if (!DateTime.TryParseExact(
            trimmed,
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out DateTime parsed))
        {
            return false;
        }

        inicioDia = DateTime.SpecifyKind(new DateTime(parsed.Year, parsed.Month, parsed.Day, 0, 0, 0), DateTimeKind.Unspecified);
        return true;
    }
}
