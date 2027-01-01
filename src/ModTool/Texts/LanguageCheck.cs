using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Aow.Formats;
using Aow.Formats.Texts;
using Aow.Game.Text;
using Aow.Rtl;
using Aow.Rtl.Host;
using Aow.Rtl.Localize;

namespace Aow.ModTool.Texts;

/// <summary>
/// Looks for mistakes in the files of a language (texts.md section 11). It reads the files and compares the places with the
/// code of the game, so the two agree. An entry that the game does not use is counted and not checked.
/// </summary>
internal sealed partial class LanguageCheck
{
    private const int ShownCount = 50;

    private readonly SortedDictionary<Mistake, List<string>> _mistakes = [];
    private readonly List<LanguageFile> _files = [];

    private LanguageCheck(string folder)
    {
        foreach (string path in LanguageFolder.Paths(folder))
        {
            try
            {
                _files.Add(LanguageFolder.ReadFile(path));
            }
            catch (ConversionException error)
            {
                Add(Mistake.BrokenFile, line: $"{Path.GetFileName(path)}, line {error.Diagnostic.Span.Line}: {error.Diagnostic.Message}");
            }
        }
    }

    /// <summary>The mistakes, each kind with one line for each place.</summary>
    public IReadOnlyDictionary<Mistake, List<string>> Mistakes => _mistakes;

    /// <summary>The kinds of mistakes, in the order of the output.</summary>
    internal enum Mistake
    {
        BrokenFile,
        CodesWithoutHeader,
        OtherLanguage,
        TwoTranslations,
        CodeAsTranslation,
        Values,
        ShortcutLetter,
        Characters,
        EnglishInPublishedFile,
        UnknownText,
        UnknownPlace,
        TooLong,
        MissingGlyph,
    }

    /// <summary>What the files alone show.</summary>
    public static LanguageCheck Files(string folder)
    {
        LanguageCheck check = ReadForGame(folder);
        foreach (LanguageFile file in check._files)
        {
            check.CheckFile(file);
            check.CheckTexts(file, english: static text => TextCode.IsCode(text) ? null : text);
        }

        return check;
    }

    /// <summary>The files without a check. The caller compares them with a game.</summary>
    internal static LanguageCheck ReadForGame(string folder)
    {
        LanguageCheck check = new(folder);
        check.CheckLanguages();
        return check;
    }

    /// <summary>What the files show together with the texts and the forms of an installed game.</summary>
    /// <param name="missing">Receives each text of the game that has no translation at one of its places.</param>
    public static LanguageCheck Game(string folder, string gameFolder, TextWriter progress, ICollection<string> missing)
    {
        LanguageCheck check = ReadForGame(folder);
        LanguageFolder language = new(check._files);
        (LanguageFolder export, IReadOnlyList<ShownText> english) = InstalledGame.Read(gameFolder, tag: "", includesAddedMaps: check._files.Any(file => file.Name == LanguageExport.AddedMapsFile), progress: progress);
        check.CheckGame(export, missing);
        if (check._files.Count != 0)
        {
            string? tag = check._files.Select(file => LanguageHeader.Field(file.Document, name: LanguageHeader.Language)).FirstOrDefault(value => value is not null && LocalizationLanguage.IsTag(value));
            check.CheckForms(english, translated: InstalledGame.Forms(gameFolder, language, tag: tag ?? "x-check"));
        }

        return check;
    }

    /// <summary>Compares the files with the texts of a game.</summary>
    internal void CheckGame(LanguageFolder export, ICollection<string> missing)
    {
        PoEntry[] entries = [.. export.Files.SelectMany(file => file.Document.Entries)];
        Dictionary<string, string> texts = [];
        HashSet<(string Code, string Reference)> places = [];
        HashSet<(string Code, string Domain)> domains = [];
        foreach (PoEntry entry in entries)
        {
            string code = PublicForm.Code(entry.Text.Text);
            _ = texts.TryAdd(code, value: entry.Text.Text);
            places.UnionWith(entry.Text.References.Select(reference => (code, reference)));
            domains.UnionWith(entry.Text.References.Select(reference => (code, Domain(reference))));
        }

        HashSet<string> references = [.. places.Select(place => place.Reference)];
        foreach (LanguageFile file in _files)
        {
            CheckFile(file);
            CheckTexts(file, english: text => texts.GetValueOrDefault(PublicForm.Code(text)) ?? (TextCode.IsCode(text) ? null : text));
            foreach (PoEntry entry in file.Document.Entries.Where(entry => entry.Text.IsUsed && !entry.IsOld))
            {
                string code = PublicForm.Code(entry.Text.Text);
                if (!texts.ContainsKey(code))
                {
                    Add(Mistake.UnknownText, line: $"{Line(file, entry)}: the game does not have this text. The places are {Places(entry)}.");
                    continue;
                }

                // A domain alone serves every place in it, and the name of a text in the code is a hint for people.
                string[] unknown = [.. entry.Text.References.Where(reference => !places.Contains((code, reference)) && !IsHint(reference)
                    && (reference.Contains('/') || !domains.Contains((code, reference))))];
                if (unknown.Length != 0)
                {
                    Add(Mistake.UnknownPlace, line: $"{Line(file, entry)}: the game does not have the text at {string.Join(separator: ", ", values: unknown)}.{(unknown.All(references.Contains) ? " Another text is there." : "")}");
                }
            }
        }

        TextCatalog catalog = new(_files.SelectMany(file => file.Document.Entries).Where(entry => !entry.IsOld).Select(entry => entry.Text), tag: "x-check");
        foreach (PoEntry entry in entries)
        {
            // The game asks for the domain of a text of the code, and the export has its name beside it.
            string[] open = [.. entry.Text.References.Select(reference => IsHint(reference) ? Domain(reference) : reference).Distinct()
                .Where(reference => !catalog.Answers(entry.Text.Text, reference))];
            if (open.Length != 0)
            {
                missing.Add($"{string.Join(separator: ' ', values: open)}: {OneLine(entry.Text.Text)}");
            }
        }
    }

    /// <summary>Compares the forms of the game in the language with the English ones. A text that is too long in English as well is no mistake of the language.</summary>
    internal void CheckForms(IReadOnlyList<ShownText> english, IReadOnlyList<ShownText> translated)
    {
        HashSet<(string, int)> tooLong = [.. english.Where(text => text.IsTooLong).Select(text => (text.Place, text.Line))];
        HashSet<(string, int, char)> missing = [.. english.SelectMany(text => text.MissingCharacters.Select(character => (text.Place, text.Line, character)))];
        HashSet<(string, int, string)> sameTexts = [.. english.Select(text => (text.Place, text.Line, text.Text))];
        foreach (ShownText text in translated.Where(text => !sameTexts.Contains((text.Place, text.Line, text.Text))))
        {
            string place = text.Line == 1 ? text.Place : $"{text.Place}, line {text.Line}";
            if (text.IsTooLong && !tooLong.Contains((text.Place, text.Line)))
            {
                Add(Mistake.TooLong, line: $"{place}: the text needs {text.Needed} {text.Unit}, and the control has {text.Room}: {OneLine(text.Text)}");
            }

            char[] newlyMissing = [.. text.MissingCharacters.Where(character => !missing.Contains((text.Place, text.Line, character)))];
            if (newlyMissing.Length != 0)
            {
                Add(Mistake.MissingGlyph, line: $"{place}: the font {text.Font} does not have {string.Join(separator: ' ', values: newlyMissing.Select(Named))}: {OneLine(text.Text)}");
            }
        }
    }

    /// <summary>Writes the mistakes and the state of each file.</summary>
    public void Write(TextWriter output, bool showsAll)
    {
        foreach ((Mistake kind, List<string> lines) in _mistakes)
        {
            output.WriteLine($"{Title(kind)}: {lines.Count}");
            WriteLines(output, lines, showsAll);
            output.WriteLine();
        }

        foreach (LanguageFile file in _files)
        {
            PoEntry[] entries = [.. file.Document.Entries.Where(entry => !entry.IsOld)];
            output.WriteLine($"{file.Name}: {entries.Count(entry => entry.HasTranslation && !entry.IsFuzzy)} translated, {entries.Count(entry => entry.IsFuzzy)} to check, "
                + $"{entries.Count(entry => !entry.HasTranslation)} without a translation, {file.Document.Entries.Count - entries.Length} old.");
        }

        int count = _mistakes.Values.Sum(lines => lines.Count);
        output.WriteLine(count == 0 ? "No mistakes." : $"{count} mistakes.");
    }

    public static void WriteLines(TextWriter output, IReadOnlyCollection<string> lines, bool showsAll)
    {
        foreach (string line in lines.Take(showsAll ? lines.Count : ShownCount))
        {
            output.WriteLine($"  {line}");
        }

        if (!showsAll && lines.Count > ShownCount)
        {
            output.WriteLine($"  ... and {lines.Count - ShownCount} more. With {Program.All} the tool writes all of them.");
        }
    }

    private static string Title(Mistake kind) => kind switch
    {
        Mistake.BrokenFile => "Files with an error, which the game does not use",
        Mistake.CodesWithoutHeader => "Codes in a file without the line for them in its header. The game does not find their texts",
        Mistake.OtherLanguage => "Files with another language in the header",
        Mistake.TwoTranslations => "Two translations of one text for one place. The later one counts",
        Mistake.Values => "Values such as %s that are not the ones of the English text",
        Mistake.CodeAsTranslation => "Translations that are a code. A translation program copied the English side of a file for passing on",
        Mistake.ShortcutLetter => "Shortcut letters. The English text has one &, and the translation needs one too",
        Mistake.Characters => "Characters that the game shows as a question mark",
        Mistake.EnglishInPublishedFile => "English texts in a file for passing on. \"text publish\" writes codes for them",
        Mistake.UnknownText => "Translations of texts that this game does not have",
        Mistake.UnknownPlace => "Places that this game does not have",
        Mistake.TooLong => "Texts that are too long for their control",
        Mistake.MissingGlyph => "Characters that the font of a control does not have. The player sees a gap",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), actualValue: kind, message: null),
    };

    private void CheckLanguages()
    {
        string[] languages = [.. _files.Select(file => LanguageHeader.Field(file.Document, name: LanguageHeader.Language) ?? "")];
        if (languages.FirstOrDefault(language => language.Length != 0) is { } first)
        {
            for (int i = 0; i < languages.Length; i++)
            {
                if (LocalizationLanguage.IsAnother(languages[i], tag: first))
                {
                    Add(Mistake.OtherLanguage, line: $"{_files[i].Name}: the header names {languages[i]}, and the first file names {first}.");
                }
            }
        }
    }

    // What does not need the English text.
    private void CheckFile(LanguageFile file)
    {
        PoDocument document = file.Document;
        bool isPublic = LanguageHeader.Field(document, name: PoFile.FormHeader) is not null;
        TextEntry[] entries = [.. document.Entries.Where(entry => !entry.IsOld).Select(entry => entry.Text)];
        foreach ((TextEntry entry, TextEntry winner, string place) in LanguageFiles.Conflicts(entries))
        {
            Add(Mistake.TwoTranslations, line: $"{file.Name}, line {entry.Line} and line {winner.Line}: {place}");
        }

        foreach (PoEntry entry in document.Entries)
        {
            if (!isPublic && TextCode.IsCode(entry.Text.Text) && !entry.IsOld)
            {
                Add(Mistake.CodesWithoutHeader, line: Line(file, entry));
            }

            if (!entry.IsOld && TextCode.IsCode(entry.Text.Translation))
            {
                Add(Mistake.CodeAsTranslation, line: Line(file, entry));
            }

            if (isPublic && !IsPublished(entry))
            {
                Add(Mistake.EnglishInPublishedFile, line: $"{Line(file, entry)}: {Places(entry)}");
            }
        }

        foreach ((Rune character, int count) in entries.Where(entry => entry.IsUsed).SelectMany(entry => UnicodeFormC.Fold(entry.Translation).EnumerateRunes())
            .Where(character => character.ToString() is not [{ } single] || !Cp1252.IsMapped(single)).CountBy(character => character).OrderBy(pair => pair.Key))
        {
            Add(Mistake.Characters, line: $"{file.Name}: {character} (U+{character.Value.ToString("X4", provider: CultureInfo.InvariantCulture)}), {count} times");
        }
    }

    /// <summary>Whether an entry has the form that is passed on, with no text of the original.</summary>
    internal static bool IsPublished(PoEntry entry)
        => new[] { entry.Text.Text, entry.Text.Plural, entry.PreviousText, entry.PreviousPlural }.All(text => text is null || TextCode.IsCode(text)) && entry.TextNotes.IsEmpty;

    private void CheckTexts(LanguageFile file, Func<string, string?> english)
    {
        foreach (PoEntry entry in file.Document.Entries.Where(entry => entry.Text.IsUsed && !entry.IsOld))
        {
            if (english(entry.Text.Text) is not { } text)
            {
                continue;
            }

            string translation = entry.Text.Translation;
            if (!TextValues.AreSame(text, translation))
            {
                Add(Mistake.Values, line: $"{Line(file, entry)}: {OneLine(text)} -> {OneLine(translation)}");
            }

            if (Shortcut.Count(text) == 1 && Shortcut.Count(translation) != 1)
            {
                Add(Mistake.ShortcutLetter, line: $"{Line(file, entry)}: {OneLine(text)} -> {OneLine(translation)}");
            }
        }
    }

    private void Add(Mistake kind, string line)
    {
        if (!_mistakes.TryGetValue(kind, out List<string>? lines))
        {
            _mistakes.Add(kind, value: lines = []);
        }

        lines.Add(line);
    }

    private static bool IsHint(string reference) => Domain(reference) is GameTexts.Messages or TextPlace.PortDomain && reference.Contains('/');

    private static string Domain(string reference) => reference.Split('/', count: 2)[0];

    private static string Line(LanguageFile file, PoEntry entry) => $"{file.Name}, line {entry.Text.Line}";

    private static string Places(PoEntry entry) => entry.Text.References.IsEmpty ? "not named" : string.Join(separator: ", ", values: entry.Text.References);

    private static string Named(char character) => $"{character} (U+{((int)character).ToString("X4", provider: CultureInfo.InvariantCulture)})";

    private static string OneLine(string text) => text.Replace("\r", newValue: "").Replace("\n", newValue: "\\n");

    [GeneratedRegex(@"(?<!&)&(?=[\p{L}\p{N}])", RegexOptions.CultureInvariant)]
    private static partial Regex Shortcut { get; }
}
