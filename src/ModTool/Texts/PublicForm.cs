using Aow.Formats.Texts;
using Aow.Rtl.Localize;

namespace Aow.ModTool.Texts;

/// <summary>Writes the form of a language that a translator passes on. It has a code for each English text (texts.md section 11).</summary>
internal static class PublicForm
{
    /// <summary>What the search for English texts leaves out. The person looks at it before the files go on.</summary>
    public const string SearchLimit = "The tool looks for whole texts of the game. It does not find a part of a text, or a short text such as a name inside a longer note, header line or label. It does not name a translation of a few words that is the same as an English text.";

    /// <param name="warnings">The places where an English text of the folder stands in what a person wrote: a note, a label, a translation, the header or the name of a file.</param>
    public static LanguageFolder From(LanguageFolder folder, ICollection<string> warnings)
    {
        Dictionary<string, string> texts = [];
        foreach (string text in folder.Files.SelectMany(file => file.Document.Entries).SelectMany(Texts).Where(text => !TextCode.IsCode(text)))
        {
            string code = TextCode.Of(text);
            if (!texts.TryAdd(code, value: text) && texts[code] != text)
            {
                throw new ToolException($"Two texts of the folder have the code {code}. Report this as a fault of the tool.");
            }
        }

        QuotedTexts quotedTexts = new(texts.Values);
        return new(folder.Files.Select(file => new LanguageFile(file.Name, document: From(file, quotedTexts, warnings))));
    }

    private static PoDocument From(LanguageFile file, QuotedTexts quotedTexts, ICollection<string> warnings)
    {
        PoDocument source = file.Document;
        PoDocument result = new();
        result.HeaderNotes.AddRange(source.HeaderNotes);
        result.HeaderFlags.AddRange(source.HeaderFlags);
        _ = result.Header.Append(source.Header);
        if (source.Header.Length == 0)
        {
            LanguageHeader.SetField(result, name: "Content-Type", value: "text/plain; charset=UTF-8");
        }

        LanguageHeader.SetField(result, name: PoFile.FormHeader, value: PoFile.PublicForm);
        result.EndNotes.AddRange(source.EndNotes);
        Warn(quotedTexts.Holds(Path.GetFileNameWithoutExtension(file.Name)), place: "the name of the file");
        Warn(quotedTexts.HoldsOneOf(source.HeaderNotes) || quotedTexts.HoldsOneOf(source.EndNotes), place: "a note of the file");
        foreach ((string name, string value) in LanguageHeader.Fields(source))
        {
            Warn(quotedTexts.Holds(value), place: $"the line {name} of the header");
        }

        foreach (PoEntry entry in source.Entries)
        {
            result.Entries.Add(entry with
            {
                Text = entry.Text with
                {
                    Text = Code(entry.Text.Text),
                    Plural = entry.Text.Plural is { } plural ? Code(plural) : null,
                    Flags = [.. entry.Text.Flags.Where(flag => !IsFormat(flag))],
                    IsCode = true,
                },
                TextNotes = [],
                PreviousText = entry.PreviousText is { } previous ? Code(previous) : null,
                PreviousPlural = entry.PreviousPlural is { } previousPlural ? Code(previousPlural) : null,
            });
            string place = entry.Text.References.IsEmpty ? $"the entry {result.Entries[^1].Text.Text}" : $"the entry of {entry.Text.References[0]}";
            Warn(quotedTexts.HoldsOneOf(entry.Notes), place: $"a note in {place}");
            Warn(quotedTexts.Holds(entry.Text.Label) || quotedTexts.Holds(entry.PreviousLabel), place: $"the label in {place}");
            Warn(quotedTexts.HoldsLong(entry.Text.Translation) || (!entry.Text.PluralTranslations.IsDefault && entry.Text.PluralTranslations.Any(quotedTexts.HoldsLong)), place: $"the translation in {place}");
        }

        return result;

        void Warn(bool isQuoted, string place)
        {
            if (isQuoted)
            {
                warnings.Add($"{file.Name}: {place} has an English text of the game. The new file has it too.");
            }
        }
    }

    /// <summary>A flag that says how the text marks its values. The tool writes it from the English text.</summary>
    public static bool IsFormat(string flag) => flag.EndsWith("-format", comparisonType: StringComparison.Ordinal);

    /// <summary>The code of a text. A text that is known by its code alone keeps it.</summary>
    public static string Code(string text) => TextCode.IsCode(text) ? text : TextCode.Of(text);

    private static IEnumerable<string> Texts(PoEntry entry)
        => new[] { entry.Text.Text, entry.Text.Plural, entry.PreviousText, entry.PreviousPlural }.OfType<string>();
}
