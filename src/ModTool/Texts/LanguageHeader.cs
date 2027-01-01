using Aow.Formats.Texts;

namespace Aow.ModTool.Texts;

/// <summary>The lines of the header of a PO file.</summary>
internal static class LanguageHeader
{
    public const string Language = "Language";
    public const string PluralForms = "Plural-Forms";

    public static string? Field(PoDocument document, string name)
        => Lines(document).Where(line => IsField(line, name)).Select(line => line[(name.Length + 1)..].Trim()).FirstOrDefault();

    /// <summary>The fields with their values, in the order of the file.</summary>
    public static IEnumerable<(string Name, string Value)> Fields(PoDocument document)
        => Lines(document).Where(line => line.IndexOf(':') > 0).Select(line => (line[..line.IndexOf(':')], line[(line.IndexOf(':') + 1)..].Trim()));

    /// <summary>Whether the field says how the bytes of a file are to be read. The tool writes every file in one way.</summary>
    public static bool IsOfFormat(string name)
        => name.ToLowerInvariant() is "mime-version" or "content-type" or "content-transfer-encoding" || name.Equals(PoFile.FormHeader, comparisonType: StringComparison.OrdinalIgnoreCase);

    /// <summary>Replaces the line of a field in its place, or adds it at the end.</summary>
    public static void SetField(PoDocument document, string name, string value)
    {
        List<string> lines = Lines(document);
        int index = lines.FindIndex(line => IsField(line, name));
        if (index < 0)
        {
            index = lines.Count;
            lines.Add("");
        }

        lines[index] = $"{name}: {value}";
        SetLines(document, lines);
    }

    public static void RemoveField(PoDocument document, string name)
        => SetLines(document, lines: [.. Lines(document).Where(line => !IsField(line, name))]);

    private static List<string> Lines(PoDocument document)
        => [.. document.Header.ToString().Split('\n', options: StringSplitOptions.RemoveEmptyEntries)];

    private static void SetLines(PoDocument document, List<string> lines)
    {
        _ = document.Header.Clear();
        foreach (string line in lines)
        {
            _ = document.Header.Append(line).Append('\n');
        }
    }

    private static bool IsField(string line, string name)
        => line.Length > name.Length && line[name.Length] == ':' && line.StartsWith(name, comparisonType: StringComparison.OrdinalIgnoreCase);
}
