using Aow.Formats.Texts;

namespace Aow.ModTool.Texts;

/// <summary>A PO file of a language folder.</summary>
internal sealed class LanguageFile(string name, PoDocument document)
{
    public string Name { get; } = name;
    public PoDocument Document { get; } = document;
}

/// <summary>The PO files of one language, in the order in which the game reads them.</summary>
internal sealed class LanguageFolder(IEnumerable<LanguageFile> files)
{
    public IReadOnlyList<LanguageFile> Files { get; } = [.. files];

    /// <summary>Reads the folder with the reader of the game. A broken file stops the tool, because it would lose the entries of it.</summary>
    public static LanguageFolder Read(string folder)
    {
        if (!Directory.Exists(folder))
        {
            throw new ToolException($"The folder {folder} does not exist.");
        }

        LanguageFolder result = new(Directory.EnumerateFiles(folder)
            .Where(path => Path.GetExtension(path).Equals(".po", comparisonType: StringComparison.OrdinalIgnoreCase) && !Path.GetFileName(path).StartsWith('.'))
            .OrderBy(path => Path.GetFileName(path), comparer: StringComparer.OrdinalIgnoreCase)
            .ThenBy(path => Path.GetFileName(path), comparer: StringComparer.Ordinal)
            .Select(path =>
            {
                using FileStream stream = File.OpenRead(path);
                return new LanguageFile(Path.GetFileName(path), document: PoFile.ReadComplete(stream, file: path).Document!);
            }));
        return result.Files.Count == 0 ? throw new ToolException($"The folder {folder} has no PO file.") : result;
    }

    /// <summary>Writes the files into a folder that is empty or new. No file is ever replaced.</summary>
    public void Write(string folder)
    {
        RequireEmpty(folder);
        _ = Directory.CreateDirectory(folder);
        foreach (LanguageFile file in Files)
        {
            using FileStream stream = new(Path.Combine(folder, file.Name), mode: FileMode.CreateNew);
            stream.Write(file.Document.ToBytes());
        }
    }

    /// <summary>A tool that finds work of the translator in its output folder stops before it does anything.</summary>
    public static void RequireEmpty(string folder)
    {
        if (File.Exists(folder) || (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any()))
        {
            throw new ToolException($"The output folder {folder} is not empty.");
        }
    }
}
