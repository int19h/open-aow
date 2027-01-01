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
    private const string Unfinished = ".unfinished-";

    public IReadOnlyList<LanguageFile> Files { get; } = [.. files];

    /// <summary>Reads the folder with the reader of the game. A broken file stops the tool, because it would lose the entries of it.</summary>
    public static LanguageFolder Read(string folder) => new(Paths(folder).Select(ReadFile));

    public static LanguageFile ReadFile(string path)
    {
        using FileStream stream = File.OpenRead(path);
        return new(Path.GetFileName(path), document: PoFile.ReadComplete(stream, file: path).Document!);
    }

    /// <summary>The PO files of a folder, in the order in which the game reads them. A folder without one is a mistake.</summary>
    public static IReadOnlyList<string> Paths(string folder)
    {
        if (!Directory.Exists(folder))
        {
            throw new ToolException($"The folder {folder} does not exist.");
        }

        string[] paths = [.. Directory.EnumerateFiles(folder)
            .Where(path => Path.GetExtension(path).Equals(".po", comparisonType: StringComparison.OrdinalIgnoreCase) && !Path.GetFileName(path).StartsWith('.'))
            .OrderBy(path => Path.GetFileName(path), comparer: StringComparer.OrdinalIgnoreCase)
            .ThenBy(path => Path.GetFileName(path), comparer: StringComparer.Ordinal)];
        return paths.Length == 0 ? throw new ToolException($"The folder {folder} has no PO file.") : paths;
    }

    /// <summary>
    /// Writes the files into a folder that is empty or new. No file is ever replaced. The files go into a folder beside it
    /// first, and that folder takes the name at the end, so a full disk or a stop in the middle leaves no half of a language.
    /// </summary>
    public void Write(string folder)
    {
        RequireEmpty(folder);
        string target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        string side = $"{target}{Unfinished}{Guid.NewGuid():N}";
        _ = Directory.CreateDirectory(side);
        try
        {
            foreach (LanguageFile file in Files)
            {
                using FileStream stream = new(Path.Combine(side, file.Name), mode: FileMode.CreateNew);
                stream.Write(file.Document.ToBytes());
            }

            if (RemoveEmpty(target))
            {
                Directory.Move(side, destDirName: target);
            }
            else
            {
                MoveFiles(side, target);
            }
        }
        catch
        {
            Directory.Delete(side, recursive: true);
            throw;
        }
    }

    // The folder of a console does not go away on Windows, and elsewhere the console would show the folder that is gone. A
    // link is the work of a person.
    private static bool RemoveEmpty(string folder)
    {
        DirectoryInfo directory = new(folder);
        if (!directory.Exists)
        {
            return true;
        }

        string current = Path.GetRelativePath(folder, path: Environment.CurrentDirectory);
        bool isOfConsole = !current.StartsWith("..", comparisonType: StringComparison.Ordinal) && !Path.IsPathRooted(current);
        if (directory.LinkTarget is not null || isOfConsole)
        {
            return false;
        }

        try
        {
            directory.Delete();
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Moves the files one by one. The first file of the language comes last. A stop in the middle leaves the folder beside
    /// the output folder, and <see cref="RequireEmpty"/> tells the person about both.
    /// </summary>
    internal static void MoveFiles(string side, string target)
    {
        List<string> movedFiles = [];
        try
        {
            foreach (string path in Directory.GetFiles(side).OrderByDescending(path => path, comparer: StringComparer.Ordinal))
            {
                string moved = Path.Combine(target, Path.GetFileName(path));
                File.Move(path, destFileName: moved);
                movedFiles.Add(moved);
            }
        }
        catch
        {
            movedFiles.ForEach(File.Delete);
            throw;
        }

        Directory.Delete(side);
    }

    /// <summary>A tool that finds work of the translator in its output folder stops before it does anything.</summary>
    public static void RequireEmpty(string folder)
    {
        if (File.Exists(folder) || (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any()))
        {
            string target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
            string? side = Path.GetDirectoryName(target) is { } parent ? Directory.EnumerateDirectories(parent, searchPattern: $"{Path.GetFileName(target)}{Unfinished}*").Order(StringComparer.Ordinal).FirstOrDefault() : null;
            throw new ToolException(side is null ? $"The output folder {folder} is not empty."
                : $"The output folder {folder} is not empty. An earlier run stopped while it filled the folder, and the rest of its files is in {side}. Look first whether one of them holds a file of yours. Then delete both folders and run the command again.");
        }
    }
}
