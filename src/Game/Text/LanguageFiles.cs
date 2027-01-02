using System.Collections.Immutable;
using System.Globalization;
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
        => error is ConversionException || PhysicalFileSystem.IsCanonicalFailure(error);

    // Installed before any form loads. A language is read on its first use, once the host has installed its logger.
    [ModuleInitializer]
    internal static void Install()
    {
        LocalizationRuntime.Install(new LanguageFiles());
        LocalizationRuntime.TextFolderHasFiles = static tag => FolderHasFiles(tag);
    }

    /// <summary>
    /// The language for what a phone shows before the settings are read. It asks <see cref="LocalizationRuntime.FirstStartTag"/>,
    /// the same answer as the game. The settings take its place when the host installs them.
    /// </summary>
    internal static void UseDeviceLanguage(string? tag)
    {
        if (RtlHost.Settings is not null || tag is null)
        {
            return;
        }

        // The initializer of the module has not run yet when nothing else of the game did.
        Install();
        LocalizationRuntime.UseUntilSettings(LocalizationRuntime.FirstStartTag(device: tag));
    }

    // A folder counts when the stored name is the tag. The listing returns that name, and a different capital is another folder.
    private static bool FolderHasFiles(string tag)
    {
        string folder = LocalizationRuntime.TextFolder;
        try
        {
            foreach (RtlFileEntry entry in RtlHost.Files.FindEntries(DelphiPaths.Combine(folder, name: "*.*"), attributes: DelphiFiles.FileAttributeDirectory))
            {
                if ((entry.Attribute & DelphiFiles.FileAttributeDirectory) == 0 || entry.Name is "." or "..")
                {
                    continue;
                }

                if (OrdinalTextComparer.Instance.Equals(entry.Name, tag))
                {
                    return Paths(tag, folder: folder).Count != 0;
                }
            }
        }
        catch (Exception error) when (IsFileFailure(error))
        {
            NoteUnreadFolder(folder, error);
        }

        return false;
    }

    public TextFiles Read(string tag, string folder)
    {
        List<TextEntry> entries = [.. EmbeddedTexts.Entries(tag)];
        List<LanguageFileFault> faults = [];
        List<string> read = [];
        IReadOnlyList<string> paths = Paths(tag, folder);
        foreach (string path in paths)
        {
            string file = ShownPath(path);
            string shortName = ReportedName(path, tag);
            try
            {
                PoFile texts = ReadFile(path, file: file);
                entries.AddRange(texts.Entries);
                NoteConflicts(file, texts.Entries);
                NotePluralRule(file, tag, texts);
                if (LocalizationLanguage.IsAnother(texts.Language, tag))
                {
                    LocalizationRuntime.NoteOnce($"The language file {file} is in the folder of the language {tag}, but its header names the language {texts.Language}. The game uses the file.");
                    faults.Add(new(PortText.LanguageFileElsewhere, shortName, tag, texts.Language ?? ""));
                }

                read.Add($"{file} ({texts.Entries.Length} texts)");
            }
            catch (Exception error) when (IsFileFailure(error))
            {
                NoteUnusedFile(file, error);
                faults.Add(ErrorLine(error) is { } line ? new(PortText.LanguageFileBroken, shortName, line.ToString(CultureInfo.InvariantCulture)) : new(PortText.LanguageFileNotRead, shortName));
            }
        }

        if (read.Count != 0)
        {
            HostLog.Information(RtlHost.Logger, text: $"The language {tag} comes from {string.Join(separator: ", ", values: read)}.");
        }

        // A variant such as pt-BR reads pt too, and only the language of the game is missed.
        if (entries.Count == 0 && paths.Count == 0 && LocalizationLanguage.TagComparer.Equals(tag, LocalizationRuntime.RunningTag) && !HasOtherTexts(tag, folder))
        {
            // The file system has a warning of its own for a folder that the host refuses.
            HostLog.Information(RtlHost.Logger, text: $"The language {tag} has no readable files in {ShownPath(DelphiPaths.Combine(folder, name: tag))}, and the texts are in English.");
            faults.Add(new(PortText.LanguageWithoutFiles, LanguageNames.Of(tag), Path.Combine("Text", tag)));
        }

        return new([.. entries], HasFolder: paths.Count != 0, Faults: [.. faults]);
    }

    // Another language than English answers for a variant: pt for pt-BR.
    private static bool HasOtherTexts(string tag, string folder)
    {
        for (string? next = tag; next is not null; next = LocalizationLanguage.Next(next))
        {
            if (LocalizationLanguage.TagComparer.Equals(next, LocalizationLanguage.English))
            {
                // A variant of English and English itself lose nothing.
                return LocalizationLanguage.TagComparer.Equals(tag.Split('-', '_')[0], LocalizationLanguage.English);
            }

            if (!EmbeddedTexts.Entries(next).IsEmpty || Paths(next, folder).Count != 0)
            {
                return true;
            }
        }

        return false;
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
        => LocalizationRuntime.NoteOnce($"The language folder {ShownPath(folder)} was not read. {error.Message}");

    /// <summary>One line for a file that the game goes on without. The start and the picker both read the file, and the line comes once.</summary>
    internal static void NoteUnusedFile(string file, Exception error)
        => LocalizationRuntime.NoteOnce(ErrorLine(error) is { } line
            ? $"The language file {file} has an error in line {line} and is not used. {Reason(error)}"
            : $"The language file {file} was not read. {Reason(error)}");

    /// <summary>
    /// The name in a message. A desktop keeps <c>Text</c>, the language and the file. A phone names a file in the player
    /// folder from that folder on, and a file in a closed folder by its file name.
    /// </summary>
    internal static string ReportedName(string path, string tag)
    {
        string fileName = DelphiPaths.ExtractFileName(path);
        if (RtlHost.PlayerSeesFiles)
        {
            return Path.Combine("Text", tag, fileName);
        }

        string host = ShownPath(path);
        return Path.IsPathRooted(host) ? PlayerFiles.ShownName(host) : fileName;
    }

    /// <summary>The path of the computer. A folder that the host refuses can refuse this too, and then the path of the game names the file.</summary>
    internal static string ShownPath(string path)
    {
        try
        {
            return RtlHost.Files.HostPath(path);
        }
        catch (Exception error) when (IsFileFailure(error))
        {
            return path;
        }
    }

    private static int? ErrorLine(Exception error)
        => error is ConversionException { Diagnostic.Span: { IsKnown: true } span } ? span.Line : null;

    private static string Reason(Exception error) => (error as ConversionException)?.Diagnostic.Message ?? error.Message;

    internal static PoFile ReadFile(string path, string file)
    {
        using Stream stream = RtlHost.Files.Open(path, mode: FileOpenMode.Read);
        return PoFile.Read(stream, file: file);
    }

    private static void NoteConflicts(string file, ImmutableArray<TextEntry> entries)
    {
        foreach ((TextEntry entry, TextEntry winner, string place) in Conflicts(entries))
        {
            LocalizationRuntime.NoteOnce($"The language file {file} has two translations for {place} in line {entry.Line} and line {winner.Line}, and the one in line {winner.Line} counts: {entry.Text.Replace("\n", newValue: "\\n")}");
        }
    }

    private static void NotePluralRule(string file, string tag, PoFile texts)
    {
        if (PluralRuleFault(texts.PluralForms, hasForms: texts.Entries.Any(static entry => entry is { Plural: not null, IsUsed: true }), tag: tag) is { } fault)
        {
            LocalizationRuntime.NoteOnce($"The language file {file} has texts with a form for each kind of number. {fault}");
        }
    }

    /// <summary>What the game does when a file has texts with forms and its header has no usable rule for them, or null.</summary>
    /// <param name="line">The line <c>Plural-Forms</c> of the header.</param>
    internal static string? PluralRuleFault(string? line, bool hasForms, string tag)
        => !hasForms || PluralRule.Read(line) is not null ? null
            : $"{(string.IsNullOrEmpty(line) ? "Its header has no line Plural-Forms" : $"The line Plural-Forms of its header has a mistake: {line}")}. "
                + (PluralRule.Of(tag) is { } known ? $"The game uses the rule that it knows for the language {tag}: {known.Text}"
                    : $"The game does not know the rule of the language {tag} and uses this one: {PluralRule.OneAndMany.Text}");

    /// <summary>
    /// The entries of one file that lose against another one, with the place. The place tells two entries apart, and a label
    /// (msgctxt) does not. So two translations of one text for one place are a mistake, and the last one counts. An entry of a
    /// later file corrects an earlier file, and that is no mistake.
    /// </summary>
    internal static IReadOnlyList<(TextEntry Entry, TextEntry Winner, string Place)> Conflicts(IReadOnlyList<TextEntry> entries)
    {
        Dictionary<(string Text, bool HasForms, string Place), TextEntry> countingEntries = [];
        List<(TextEntry, TextEntry, string)> conflicts = [];
        foreach (TextEntry entry in entries.Where(entry => entry.IsUsed).Reverse())
        {
            SortedSet<int> lines = [];
            foreach (string place in entry.References.IsEmpty ? [""] : entry.References)
            {
                // An entry with forms serves only a text with a number, so it is no second translation of a single entry.
                (string, bool, string) key = (entry.Text, entry.Plural is not null, place);
                if (!countingEntries.TryAdd(key, value: entry) && countingEntries[key] is var winner
                    && !HasSameTranslation(winner, entry) && lines.Add(winner.Line))
                {
                    conflicts.Add((entry, winner, place.Length == 0 ? "every place" : place));
                }
            }
        }

        conflicts.Reverse();
        return conflicts;

        static bool HasSameTranslation(TextEntry winner, TextEntry entry)
            => entry.Plural is null ? winner.Translation == entry.Translation : winner.PluralTranslations.SequenceEqual(entry.PluralTranslations);
    }
}
