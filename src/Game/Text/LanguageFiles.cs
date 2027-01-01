using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Aow.Formats;
using Aow.Formats.Texts;
using Aow.Rtl;
using Aow.Rtl.Host;
using Aow.Rtl.Localize;

namespace Aow.Game.Text;

/// <summary>
/// The text files of a language: the file of the port first, then the files in the folder of the language in the order
/// of their names (docs/specs/texts.md).
/// </summary>
internal sealed class LanguageFiles : ITextSource
{
    private const string Pattern = "*.po";

    // A file system reports the failures of a file and of a path with these.
    internal static bool IsFileFailure(Exception error)
        => error is ConversionException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;

    // Installed before any form loads. A language is read on its first use, once the host has installed its logger.
    [ModuleInitializer]
    internal static void Install() => LocalizationRuntime.Install(new LanguageFiles());

    public TextFiles Read(string tag, string folder)
    {
        List<TextEntry> entries = [.. EmbeddedTexts.Entries(tag)];
        List<string> faults = [];
        List<string> read = [];
        IReadOnlyList<string> paths = Paths(tag, folder);
        foreach (string path in paths)
        {
            string file = RtlHost.Files.HostPath(path);
            try
            {
                PoFile texts = ReadFile(path, file: file);
                entries.AddRange(texts.Entries);
                NoteConflicts(file, texts.Entries);
                if (LocalizationLanguage.IsAnother(texts.Language, tag))
                {
                    string message = $"The language file {file} is in the folder of the language {tag}, but its header names the language {texts.Language}. The game uses the file.";
                    HostLog.Warning(RtlHost.Logger, text: message);
                    faults.Add(message);
                }

                read.Add($"{file} ({texts.Entries.Length} texts)");
            }
            catch (Exception error) when (IsFileFailure(error))
            {
                string fault = Sentence(file, error);
                HostLog.Error(RtlHost.Logger, text: fault);
                faults.Add(fault);
            }
        }

        if (read.Count != 0)
        {
            HostLog.Information(RtlHost.Logger, text: $"The language {tag} comes from {string.Join(separator: ", ", values: read)}.");
        }

        return new([.. entries], HasFolder: paths.Count != 0, Faults: [.. faults]);
    }

    /// <summary>The files in the folder of the language, in the order of their names.</summary>
    internal static IReadOnlyList<string> Paths(string tag, string folder)
    {
        string languageFolder = DelphiPaths.Combine(folder, name: tag);
        try
        {
            // macOS writes a second file for each one on a foreign disk, and its name starts with a period.
            return [.. RtlHost.Files.FindEntries(DelphiPaths.Combine(languageFolder, name: Pattern), attributes: DelphiFiles.FileAttributeAnyFile & ~DelphiFiles.FileAttributeDirectory)
                .Where(entry => !entry.Name.StartsWith('.'))
                .Select(entry => DelphiPaths.Combine(languageFolder, name: entry.Name))];
        }
        catch (Exception error) when (IsFileFailure(error))
        {
            NoteUnreadFolder(languageFolder, error);
            return [];
        }
    }

    // The file system has a line of its own for a folder that the host refuses. This one is for any other failure.
    internal static void NoteUnreadFolder(string folder, Exception error)
        => HostLog.Warning(RtlHost.Logger, text: $"The language folder {RtlHost.Files.HostPath(folder)} was not read. {error.Message}");

    internal static PoFile ReadFile(string path, string file)
    {
        using Stream stream = RtlHost.Files.Open(path, mode: FileOpenMode.Read);
        return PoFile.Read(stream, file: file);
    }

    // The place tells two entries apart, and a label (msgctxt) does not. So two translations of one text for one place are
    // a mistake, and the last one counts. An entry of a later file corrects an earlier file, and that is no mistake.
    private static void NoteConflicts(string file, ImmutableArray<TextEntry> entries)
    {
        Dictionary<(string Text, string Place), TextEntry> countingEntries = [];
        List<string> conflicts = [];
        foreach (TextEntry entry in entries.Where(entry => entry.IsUsed).Reverse())
        {
            SortedSet<int> lines = [];
            foreach (string place in entry.References.IsEmpty ? [""] : entry.References)
            {
                if (!countingEntries.TryAdd((entry.Text, place), value: entry) && countingEntries[(entry.Text, place)] is var winner
                    && winner.Translation != entry.Translation && lines.Add(winner.Line))
                {
                    string shownPlace = place.Length == 0 ? "every place" : place;
                    conflicts.Add($"The language file {file} has two translations for {shownPlace} in line {entry.Line} and line {winner.Line}, and the one in line {winner.Line} counts: {entry.Text.Replace("\n", newValue: "\\n")}");
                }
            }
        }

        foreach (string conflict in Enumerable.Reverse(conflicts))
        {
            HostLog.Warning(RtlHost.Logger, text: conflict);
        }
    }

    internal static string Sentence(string file, Exception error)
        => error is ConversionException { Diagnostic: { Span.IsKnown: true } diagnostic }
            ? $"The language file {file} has an error in line {diagnostic.Span.Line} and is not used. {diagnostic.Message}"
            : $"The language file {file} was not read. {(error as ConversionException)?.Diagnostic.Message ?? error.Message}";
}
