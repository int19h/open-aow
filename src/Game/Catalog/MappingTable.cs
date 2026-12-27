using System.Globalization;
using System.Text;
using Aow.Rtl.Host;

namespace Aow.Game.Catalog;

/// <summary>A committed base-game mapping between permanent names and original-format indices.</summary>
public sealed class MappingTable
{
    private readonly Dictionary<string, MappingTableRow> _byName;
    private readonly Dictionary<string, MappingTableRow> _byOriginalIndex;
    private readonly Dictionary<string, MappingTableRow> _byResourceId;

    internal MappingTable(string fileName, string contents)
    {
        FileName = fileName;
        string[] lines = contents.Split('\n', options: StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length < 2)
        {
            throw new InvalidDataException($"{fileName} has no mapping rows.");
        }

        string[] header = Header(lines[0]);
        int nameColumn = Array.IndexOf(header, value: "name");
        int libraryColumn = Array.IndexOf(header, value: "library");
        int listColumn = Array.IndexOf(header, value: "list");
        int resourceIdColumn = Array.IndexOf(header, value: "resourceId");
        int indexColumn = IndexColumn(header);
        if (nameColumn < 0 || indexColumn < 0)
        {
            throw new InvalidDataException($"{fileName} lacks its name or original-index column.");
        }

        List<MappingTableRow> rows = [];
        _byName = [with(OrdinalTextComparer.Instance)];
        _byOriginalIndex = [with(OrdinalTextComparer.Instance)];
        _byResourceId = [with(OrdinalTextComparer.Instance)];
        for (int lineIndex = 1; lineIndex < lines.Length; lineIndex++)
        {
            string[] columns = lines[lineIndex].TrimEnd('\r').Split(',');
            if (columns.Length != header.Length)
            {
                throw new InvalidDataException($"{fileName} line {lineIndex + 1} has {columns.Length} columns, expected {header.Length}.");
            }

            string name = columns[nameColumn];
            if (!IsName(name))
            {
                throw new InvalidDataException($"{fileName} line {lineIndex + 1} has invalid name '{name}'.");
            }

            if (!int.TryParse(columns[indexColumn], style: NumberStyles.Integer, provider: CultureInfo.InvariantCulture, result: out int originalIndex))
            {
                throw new InvalidDataException($"{fileName} line {lineIndex + 1} has an invalid original index.");
            }

            string? library = libraryColumn >= 0 ? columns[libraryColumn] : null;
            string? list = listColumn >= 0 ? columns[listColumn] : null;
            int? resourceId = resourceIdColumn >= 0
                ? ParseInteger(columns[resourceIdColumn], fileName: fileName, lineIndex: lineIndex, column: "resource id")
                : null;
            MappingTableRow row = new(name, originalIndex: originalIndex, library: library, list: list, resourceId: resourceId);
            if (!_byName.TryAdd(NameKey(name, library: library), value: row))
            {
                throw new InvalidDataException($"{fileName} repeats name '{name}' in library '{library}'.");
            }

            if (!_byOriginalIndex.TryAdd(OriginalKey(originalIndex, library: library ?? list), value: row))
            {
                throw new InvalidDataException($"{fileName} repeats original index {originalIndex} in library or list '{library ?? list}'.");
            }

            if (resourceId is not null && !_byResourceId.TryAdd(OriginalKey(resourceId.Value, library: library ?? list), value: row))
            {
                throw new InvalidDataException($"{fileName} repeats resource id {resourceId} in list '{list}'.");
            }

            rows.Add(row);
        }

        Rows = rows;
    }

    public string FileName { get; }
    public IReadOnlyList<MappingTableRow> Rows { get; }

    public static MappingTable Load(string fileName)
    {
        string resourceName = $"Aow.Game.Catalog.Maps.{fileName}";
        using Stream stream = typeof(MappingTable).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidDataException($"Missing embedded catalog mapping {resourceName}.");
        using StreamReader reader = new(stream, encoding: Encoding.UTF8, detectEncodingFromByteOrderMarks: false);
        return new MappingTable(fileName, contents: reader.ReadToEnd());
    }

    public MappingTableRow? FindName(string name, string? library = null)
        => _byName.GetValueOrDefault(NameKey(name, library: library));

    public MappingTableRow? FindOriginalIndex(int originalIndex, string? library = null, string? list = null)
        => _byOriginalIndex.GetValueOrDefault(OriginalKey(originalIndex, library: library ?? list));

    public MappingTableRow? FindResourceId(int resourceId, string list)
        => _byResourceId.GetValueOrDefault(OriginalKey(resourceId, library: list));

    public int? OriginalIndexOf(string name, string? library = null) => FindName(name, library: library)?.OriginalIndex;

    public string? NameOf(int originalIndex, string? library = null, string? list = null)
        => FindOriginalIndex(originalIndex, library: library, list: list)?.Name;

    public string? NameOfResourceId(int resourceId, string list) => FindResourceId(resourceId, list)?.Name;

    private static string[] Header(string line)
    {
        string[] header = line.TrimEnd('\r').Split(',');
        return header.Distinct(OrdinalTextComparer.Instance).Count() == header.Length
            ? header
            : throw new InvalidDataException("A catalog mapping repeats a column name.");
    }

    private static int ParseInteger(string text, string fileName, int lineIndex, string column)
        => int.TryParse(text, style: NumberStyles.Integer, provider: CultureInfo.InvariantCulture, result: out int value)
            ? value
            : throw new InvalidDataException($"{fileName} line {lineIndex + 1} has an invalid {column}.");

    private static int IndexColumn(string[] header)
    {
        int result = -1;
        foreach (string name in new[] { "slot", "libraryId", "textId" })
        {
            int column = Array.IndexOf(header, value: name);
            if (column >= 0)
            {
                if (result >= 0)
                {
                    throw new InvalidDataException("A catalog mapping has more than one original-index column.");
                }

                result = column;
            }
        }

        return result;
    }

    private static string NameKey(string name, string? library) => $"{library}\0{name}";

    private static string OriginalKey(int originalIndex, string? library)
        => string.Create(CultureInfo.InvariantCulture, handler: $"{library}\0{originalIndex}");

    private static bool IsName(string name)
        => name.Length != 0 && name.All(static character => character is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '.');
}
