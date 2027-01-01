using Aow.Formats.Texts;
using Aow.Rtl.Localize;

namespace Aow.ModTool.Texts;

/// <summary>Writes the form of a language that a translator passes on. It has a code for each English text (texts.md section 11).</summary>
internal static class PublicForm
{
    // A shorter text, such as one word, also stands in a note by chance.
    private const int QuotedTextLength = 16;

    /// <param name="warnings">The places where a person wrote an English text of the folder into a note, a label or a translation.</param>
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

        string[] longTexts = [.. texts.Values.Where(text => text.Length >= QuotedTextLength && text.Any(char.IsWhiteSpace))];
        return new(folder.Files.Select(file => new LanguageFile(file.Name, document: From(file, longTexts, warnings))));
    }

    private static PoDocument From(LanguageFile file, string[] longTexts, ICollection<string> warnings)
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
        Warn([.. source.HeaderNotes, .. source.EndNotes], place: "the notes of the file");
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
            });
            Warn([.. entry.Notes, entry.Text.Label ?? "", entry.PreviousLabel ?? "", entry.Text.Translation],
                place: entry.Text.References.IsEmpty ? $"the entry {result.Entries[^1].Text.Text}" : $"the entry of {entry.Text.References[0]}");
        }

        return result;

        void Warn(string[] written, string place)
        {
            if (written.Any(text => text.Length >= QuotedTextLength && longTexts.Any(longText => text.Contains(longText, comparisonType: StringComparison.Ordinal))))
            {
                warnings.Add($"{file.Name}: {place} has an English text of the game in a note, a label or the translation. The new file has it too.");
            }
        }
    }

    /// <summary>A flag that says how the text marks its values. The tool writes it from the English text.</summary>
    public static bool IsFormat(string flag) => flag.EndsWith("-format", comparisonType: StringComparison.Ordinal);

    /// <summary>The code of a text. A text that is known by its code alone keeps it.</summary>
    public static string Code(string text) => TextCode.IsCode(text) ? text : TextCode.Of(text);

    private static IEnumerable<string> Texts(PoEntry entry)
        => new[] { entry.Text.Text, entry.Text.Plural, entry.PreviousText }.OfType<string>();
}
