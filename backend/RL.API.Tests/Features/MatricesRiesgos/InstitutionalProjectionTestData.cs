using System.Text.Json;
using System.Text.Json.Nodes;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Contracts;

namespace RL.API.Tests.Features.MatricesRiesgos;

internal static class InstitutionalProjectionTestData
{
    internal static InstitutionalProjectionSource CreateSource()
    {
        string answers = """
            {"area_principal":"Sección de Cumplimiento","area_consolidada":"Sección de Cumplimiento","tipo_riesgo":"Operativo","procedimiento":"PROC-1","objetivos_estrategicos":["OBJ-1"],"frecuencia_inherente":1,"impacto_inherente":3,"dueno_riesgo":"Responsable","regimen_afectado":"Régimen","transversalidad":"No","respuesta_riesgo":"Aceptar"}
            """;
        JsonObject calculations = new();
        foreach (int fieldNumber in new[] { 12, 13, 34, 35, 36, 37, 38, 50, 51, 52, 53, 54, 55, 56, 57, 58, 59, 60, 61, 62, 63, 64, 65, 66, 67, 68, 69 })
            calculations[FormulaKey(fieldNumber)] = fieldNumber is 13 or 34 or 38 ? "Riesgo bajo" : fieldNumber == 12 ? 3 : 1;
        foreach (int fieldNumber in new[] { 22, 23, 26, 27, 30, 31 })
            calculations[FormulaKey(fieldNumber)] = fieldNumber is 22 or 26 or 30 ? "Razonable" : 0.3m;

        return new(
            new EvaluacionRiesgoDto { EvaId = 123, EvaRiesgoId = 456, EvaDataJson = answers, EvaDataCalcJson = calculations.ToJsonString(), EvaVri = 3, EvaVrr = 1 },
            new RiesgoDto { RieId = 456, RieCodigo = "ROP-CUMP-59", RieNombre = "Riesgo inherente institucional", RieDescripcion = "Evaluación narrativa institucional" },
            Array.Empty<ControlRiesgoDto>(),
            new MitigacionBloque4Dto(),
            new MatrizBloque6Dto());
    }

    private static string FormulaKey(int fieldNumber)
    {
        string manifestPath = Path.Combine(FindRepositoryRoot(), "backend", "RL.API", "Features", "MatricesRiesgos", "Contracts", "matriz_riesgos_campos_canonicos_manifest.json");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
        JsonElement field = manifest.RootElement.EnumerateArray().Single(item => item.GetProperty("number").GetInt32() == fieldNumber);
        string mapping = field.GetProperty("dbOrEntityMapping").GetString()!;
        return mapping[(mapping.LastIndexOf("->", StringComparison.Ordinal) + 2)..].Trim();
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "AGENTS.md"))) directory = directory.Parent;
        return directory?.FullName ?? throw new DirectoryNotFoundException("Repository root was not found.");
    }
}
