using System.Text;

namespace Aow.Formats.Texts;

/// <summary>
/// A PO file with its notes and its old entries. It writes the one layout that the tool knows, so a document that is read
/// and written again is the same byte for byte once the tool wrote it.
/// </summary>
public sealed class PoDocument
{
    public List<string> HeaderNotes { get; } = [];
    public List<string> HeaderTextNotes { get; } = [];
    public List<string> HeaderFlags { get; } = [];

    /// <summary>The lines of the header, each with its line feed.</summary>
    public StringBuilder Header { get; } = new();

    public List<PoEntry> Entries { get; } = [];

    /// <summary>The notes after the last entry.</summary>
    public List<string> EndNotes { get; } = [];

    /// <summary>The bytes of the file: UTF-8 without a byte order mark, and a line feed after each line.</summary>
    public byte[] ToBytes() => new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetBytes(ToString());

    public override string ToString()
    {
        StringBuilder output = new();
        if (Header.Length != 0)
        {
            WriteNotes(output, mark: "#", notes: HeaderNotes);
            WriteNotes(output, mark: "#.", notes: HeaderTextNotes);
            WriteFlags(output, flags: HeaderFlags);
            _ = output.Append("msgid \"\"\n");
            WriteField(output, mark: "", keyword: "msgstr", text: Header.ToString());
        }

        // The old entries stand at the end, as in the files of other programs.
        foreach (PoEntry entry in Entries.Where(entry => !entry.IsOld).Concat(Entries.Where(entry => entry.IsOld)))
        {
            StartBlock(output);
            Write(output, entry);
        }

        if (EndNotes.Count != 0)
        {
            StartBlock(output);
            WriteNotes(output, mark: "#", notes: EndNotes);
        }

        return output.ToString();
    }

    private static void StartBlock(StringBuilder output)
    {
        if (output.Length != 0)
        {
            _ = output.Append('\n');
        }
    }

    private static void Write(StringBuilder output, PoEntry entry)
    {
        WriteNotes(output, mark: "#", entry.Notes);
        if (entry.IsOld)
        {
            // The form in which gettext writes an old entry. It has no notes about the text and no places.
            WriteReferences(output, entry.Text.References, mark: $"#{PoFile.OldPlaces}");
        }
        else
        {
            WriteNotes(output, mark: "#.", notes: entry.TextNotes);
            WriteReferences(output, entry.Text.References, mark: "#: ");
        }

        WriteFlags(output, entry.Text.Flags);
        string mark = entry.IsOld ? "#~ " : "";
        string previousMark = entry.IsOld ? "#~| " : "#| ";
        if (entry.PreviousLabel is { } previousLabel)
        {
            WriteField(output, mark: previousMark, keyword: "msgctxt", text: previousLabel);
        }

        if (entry.PreviousText is { } previousText)
        {
            WriteField(output, mark: previousMark, keyword: "msgid", text: previousText);
        }

        if (entry.PreviousPlural is { } previousPlural)
        {
            WriteField(output, mark: previousMark, keyword: "msgid_plural", text: previousPlural);
        }

        if (entry.Text.Label is { } label)
        {
            WriteField(output, mark: mark, keyword: "msgctxt", text: label);
        }

        WriteField(output, mark: mark, keyword: "msgid", text: entry.Text.Text);
        if (entry.Text.Plural is { } plural)
        {
            WriteField(output, mark: mark, keyword: "msgid_plural", text: plural);
            for (int i = 0; i < entry.Text.PluralTranslations.Length; i++)
            {
                WriteField(output, mark: mark, keyword: $"msgstr[{i}]", text: entry.Text.PluralTranslations[i]);
            }
        }
        else
        {
            WriteField(output, mark: mark, keyword: "msgstr", text: entry.Text.Translation);
        }
    }

    private static void WriteNotes(StringBuilder output, string mark, IEnumerable<string> notes)
    {
        foreach (string note in notes)
        {
            _ = output.Append(mark).Append(note).Append('\n');
        }
    }

    private static void WriteFlags(StringBuilder output, IReadOnlyCollection<string> flags)
    {
        if (flags.Count != 0)
        {
            _ = output.Append("#, ").AppendJoin(separator: ", ", values: flags).Append('\n');
        }
    }

    // A text with many places gets several lines. The length is that of the other programs for this format.
    private static void WriteReferences(StringBuilder output, IReadOnlyCollection<string> references, string mark)
    {
        const int lineLength = 79;
        int length = 0;
        foreach (string reference in references)
        {
            if (length != 0 && length + 1 + reference.Length > lineLength)
            {
                _ = output.Append('\n');
                length = 0;
            }

            _ = output.Append(length == 0 ? mark : " ").Append(reference);
            length += (length == 0 ? mark.Length : 1) + reference.Length;
        }

        if (length != 0)
        {
            _ = output.Append('\n');
        }
    }

    // A text with line breaks gets one line for each of its lines, below an empty one.
    private static void WriteField(StringBuilder output, string mark, string keyword, string text)
    {
        _ = output.Append(mark).Append(keyword).Append(' ');
        int firstBreak = text.IndexOf('\n');
        if (firstBreak < 0 || firstBreak == text.Length - 1)
        {
            WriteQuoted(output, text);
            return;
        }

        WriteQuoted(output, text: "");
        for (int start = 0; start < text.Length;)
        {
            int end = text.IndexOf('\n', startIndex: start);
            int next = end < 0 ? text.Length : end + 1;
            _ = output.Append(mark);
            WriteQuoted(output, text: text[start..next]);
            start = next;
        }
    }

    private static void WriteQuoted(StringBuilder output, string text)
    {
        _ = output.Append('"');
        foreach (char character in text)
        {
            _ = character switch
            {
                '\a' => output.Append("\\a"),
                '\b' => output.Append("\\b"),
                '\f' => output.Append("\\f"),
                '\n' => output.Append("\\n"),
                '\r' => output.Append("\\r"),
                '\t' => output.Append("\\t"),
                '\v' => output.Append("\\v"),
                '"' => output.Append("\\\""),
                '\\' => output.Append("\\\\"),
                _ => output.Append(character),
            };
        }

        _ = output.Append("\"\n");
    }
}
