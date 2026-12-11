using System.Text.RegularExpressions;

namespace RL.API.Features.Catalogos.Persistence;

/// <summary>
/// Extracts the executable PL/SQL block from an approved SQL*Plus wrapper.
/// SQL*Plus directives are accepted only outside the block and only in the
/// exact forms used by the governance scripts; content inside PL/SQL is never
/// filtered.
/// </summary>
public static class CatalogGovernanceScriptExtractor
{
    private static readonly Regex ExternalDirective = new(
        @"^\s*(?:SET SERVEROUTPUT ON|WHENEVER SQLERROR EXIT SQL\.SQLCODE(?: ROLLBACK)?)\s*$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase,
        TimeSpan.FromMilliseconds(100));

    public static async Task<string> ExtractAsync(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("No existe el script DBA autorizado.", path);

        string raw = await File.ReadAllTextAsync(path);
        return Extract(raw, Path.GetFileName(path));
    }

    public static string Extract(string raw, string sourceName = "script DBA")
    {
        string normalized = raw.Replace("\r\n", "\n").Replace("\r", "\n");
        string[] lines = normalized.Split('\n');
        int start = Array.FindIndex(lines, line =>
            line.TrimStart().StartsWith("DECLARE", StringComparison.OrdinalIgnoreCase)
            || line.TrimStart().StartsWith("BEGIN", StringComparison.OrdinalIgnoreCase));
        int end = start < 0 ? -1 : Array.FindIndex(lines, start + 1, line => line.Trim() == "/");
        if (start < 0 || end <= start)
            throw new InvalidOperationException($"El script DBA no contiene un bloque PL/SQL completo: {sourceName}.");

        foreach (string line in lines[..start].Concat(lines[(end + 1)..]))
        {
            string trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith("--", StringComparison.Ordinal))
                continue;
            if (!ExternalDirective.IsMatch(line))
                throw new InvalidOperationException($"Directiva SQL*Plus no contemplada fuera del bloque en {sourceName}.");
        }

        return string.Join("\n", lines[start..end]);
    }
}
