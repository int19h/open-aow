using System.Collections.Immutable;
using System.Text;
using Aow.Rtl.Localize;

namespace Aow.Formats.Texts;

/// <summary>A PO file in one of its two forms. The game picks the form of a text with a number by <see cref="PluralRule"/>.</summary>
public sealed class PoFile
{
    /// <summary>The header line of a file that has codes in place of the English texts (<see cref="TextCode"/>).</summary>
    public const string FormHeader = "X-OpenAoW-Form";

    /// <summary>
    /// The start of a note with the places of an old entry. The programs of gettext drop the lines "#:" of an old entry, and
    /// they keep its notes.
    /// </summary>
    internal const string OldPlaces = " aowmod place: ";

    /// <summary>The value of <see cref="FormHeader"/> in such a file.</summary>
    public const string PublicForm = "public";

    public string? Language { get; private set; }
    public string? ContentType { get; private set; }
    public string? PluralForms { get; private set; }

    /// <summary>The rule in <see cref="PluralForms"/>, or null when the header has none or one with a mistake.</summary>
    public PluralRule? PluralRule { get; private set; }

    /// <summary>Whether the file has codes in place of the English texts. An entry that a person adds to it with its text works too.</summary>
    public bool IsPublic { get; private set; }

    public ImmutableArray<TextEntry> Entries { get; private set; }

    /// <summary>The file with all that stands beside its texts, or null when the game read it.</summary>
    public PoDocument? Document { get; private set; }

    /// <summary>Reads what the game uses. A mistake in a note or in an old entry does not matter to it.</summary>
    public static PoFile Read(Stream stream, string file) => Read(stream, file: file, isComplete: false);

    /// <summary>Reads the notes, the earlier English texts and the old entries too, so that a tool can write all of them again.</summary>
    public static PoFile ReadComplete(Stream stream, string file) => Read(stream, file: file, isComplete: true);

    private static PoFile Read(Stream stream, string file, bool isComplete)
    {
        using MemoryStream copy = new();
        stream.CopyTo(copy);
        return new Reader(copy.ToArray(), file: file, isComplete: isComplete).Read();
    }

    private sealed class Reader(byte[] bytes, string file, bool isComplete, int linesBefore = 0, bool isWholeFile = true)
    {
        private static readonly UTF8Encoding s_utf8 = new(false, throwOnInvalidBytes: true);
        private int _offset;
        private int _line;
        private int _start;
        private int _nextStart;
        private string? _current;

        private TextSpan Position => new(_start, Line: _line + linesBefore, Column: 1);

        private ConversionException Error(string message, TextSpan? position = null)
            => new(new FormatDiagnostic(Codes.Po, Message: message) { File = file, Span = position ?? Position });

        // Decode one line at a time so an encoding error names the line that contains it.
        private void Advance()
        {
            if (_offset == bytes.Length)
            {
                _current = null;
                return;
            }

            _start = _nextStart;
            _line++;
            int end = Array.IndexOf(bytes, value: (byte)10, startIndex: _offset);
            if (end < 0)
            {
                end = bytes.Length;
            }

            try
            {
                string line = s_utf8.GetString(bytes, index: _offset, count: end - _offset);
                if (_line == 1 && line.StartsWith('\uFEFF'))
                {
                    line = line[1..];
                }

                _current = line.Trim();
                _offset = end == bytes.Length ? end : end + 1;
                _nextStart += line.Length + 1;
            }
            catch (DecoderFallbackException)
            {
                throw Error("The line is not UTF-8.");
            }
        }

        public PoFile Read()
        {
            PoFile result = new();
            List<TextEntry> entries = [];
            PoDocument document = new();
            Advance();
            bool first = true;
            TextSpan headerPosition = Position;
            while (_current is not null)
            {
                List<string> references = [];
                List<string> flags = [];
                Comments comments = new();
                while (_current is "" || _current?.StartsWith('#') == true)
                {
                    if (isComplete && comments.Take(_current, lineNumber: _line + linesBefore))
                    {
                        Advance();
                        continue;
                    }

                    if (_current.StartsWith("#:", comparisonType: StringComparison.Ordinal))
                    {
                        references.AddRange(_current[2..].Split((char[]?)null, options: StringSplitOptions.RemoveEmptyEntries));
                    }
                    else if (_current.StartsWith("#,", comparisonType: StringComparison.Ordinal))
                    {
                        flags.AddRange(_current[2..].Split(',', options: StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
                    }
                    else if (_current.StartsWith("#~", comparisonType: StringComparison.Ordinal))
                    {
                        if (isComplete)
                        {
                            document.Entries.AddRange(OldEntries(comments, references, flags)
                                .Select(entry => entry with { Text = entry.Text with { IsCode = result.IsPublic && TextCode.IsCode(entry.Text.Text) } }));
                            comments = new();
                            references.Clear();
                            flags.Clear();
                            continue;
                        }

                        references.Clear();
                        flags.Clear();
                    }

                    Advance();
                }

                if (_current is null)
                {
                    document.EndNotes.AddRange(comments.Notes);
                    break;
                }

                string? label = At("msgctxt") ? Field("msgctxt") : null;
                TextSpan start = Position;
                string text = Field("msgid");
                if (text.Length == 0 && label is null)
                {
                    if (!first)
                    {
                        throw Error("The header must be the first entry.", position: start);
                    }

                    document.HeaderNotes.AddRange(comments.Notes);
                    document.HeaderTextNotes.AddRange(comments.TextNotes);
                    document.HeaderFlags.AddRange(flags);
                    headerPosition = start;
                    Header(result, document);
                }
                else if (At("msgid_plural"))
                {
                    string plural = Field("msgid_plural");
                    List<string> translations = [];
                    do
                    {
                        translations.Add(Field($"msgstr[{translations.Count}]"));
                    }
                    while (_current?.StartsWith("msgstr[", comparisonType: StringComparison.Ordinal) == true);
                    entries.Add(new(text, Translation: "", References: [.. references], Flags: [.. flags], Label: label,
                        Plural: plural, PluralTranslations: [.. translations], Line: start.Line, IsCode: result.IsPublic && TextCode.IsCode(text), PluralRule: result.PluralRule));
                    document.Entries.Add(Complete(entries[^1], comments));
                }
                else
                {
                    entries.Add(new(text, Translation: Field("msgstr"), References: [.. references], Flags: [.. flags], Label: label, Line: start.Line, IsCode: result.IsPublic && TextCode.IsCode(text), PluralRule: result.PluralRule));
                    document.Entries.Add(Complete(entries[^1], comments));
                }

                first = false;
            }

            if (!result.IsPublic && isWholeFile && HasCodesInPlaceOfTexts(entries))
            {
                throw Error($"Nearly every text has the form of a code, and the header does not have the line {FormHeader}: {PublicForm}. For a file with codes, add the line to the header: a translation program can remove it. For a file whose own texts have this form, put them into a file with other texts.", position: headerPosition);
            }

            result.Entries = [.. entries];
            result.Document = isComplete ? document : null;
            return result;
        }

        // Without the line in the header the game takes each code for an English text, and no translation is ever found.
        private static bool HasCodesInPlaceOfTexts(List<TextEntry> entries)
            => entries.Count != 0 && entries.Count(entry => TextCode.IsCode(entry.Text)) * 10 >= entries.Count * 9;

        private PoEntry Complete(TextEntry entry, Comments comments)
        {
            string? previousLabel = null;
            string? previousText = null;
            string? previousPlural = null;
            if (comments.Previous.Length != 0)
            {
                Reader reader = new(Encoding.UTF8.GetBytes(comments.Previous.ToString()), file: file, isComplete: false, linesBefore: comments.PreviousLine - 1);
                reader.Advance();
                previousLabel = reader.At("msgctxt") ? reader.Field("msgctxt") : null;
                previousText = reader.At("msgid") ? reader.Field("msgid") : null;
                previousPlural = reader.At("msgid_plural") ? reader.Field("msgid_plural") : null;
            }

            return new(entry, Notes: [.. comments.Notes], TextNotes: [.. comments.TextNotes], PreviousText: previousText, PreviousLabel: previousLabel, PreviousPlural: previousPlural);
        }

        // An old entry is an entry behind "#~". The same reader takes it once the marks are off.
        private IEnumerable<PoEntry> OldEntries(Comments comments, List<string> references, List<string> flags)
        {
            int before = _line + linesBefore - 1;
            StringBuilder lines = new();
            while (_current?.StartsWith("#~", comparisonType: StringComparison.Ordinal) == true)
            {
                string line = _current[2..].TrimStart();
                _ = lines.Append(line.StartsWith('|') ? "#" : "").Append(line).Append('\n');
                Advance();
            }

            PoFile old = new Reader(Encoding.UTF8.GetBytes(lines.ToString()), file: file, isComplete: true, linesBefore: before, isWholeFile: false).Read();
            List<PoEntry> entries = [.. old.Document!.Entries];
            if (entries.Count != 0)
            {
                PoEntry first = entries[0];
                bool hasPrevious = first.PreviousText is not null;
                PoEntry outside = hasPrevious ? first : Complete(first.Text, comments);
                string[] notes = [.. comments.Notes, .. first.Notes];
                references = [.. references, .. notes.Where(IsPlaces).SelectMany(static note => note[OldPlaces.Length..].Split((char[]?)null, options: StringSplitOptions.RemoveEmptyEntries))];
                entries[0] = first with
                {
                    Text = first.Text with { References = [.. references, .. first.Text.References], Flags = [.. flags, .. first.Text.Flags] },
                    Notes = [.. notes.Where(static note => !IsPlaces(note))],
                    TextNotes = [.. comments.TextNotes, .. first.TextNotes],
                    PreviousText = outside.PreviousText,
                    PreviousLabel = outside.PreviousLabel,
                    PreviousPlural = outside.PreviousPlural,
                };
            }

            return entries.Select(entry => entry with { IsOld = true });

            static bool IsPlaces(string note) => note.StartsWith(OldPlaces, comparisonType: StringComparison.Ordinal);
        }

        private void Header(PoFile result, PoDocument document)
        {
            StringBuilder field = new();
            TextSpan start = Position;
            foreach (string part in Parts("msgstr"))
            {
                if (field.Length == 0)
                {
                    start = Position;
                }

                _ = document.Header.Append(part);
                foreach (char character in part)
                {
                    if (character == '\n')
                    {
                        HeaderField(result, field: field.ToString(), position: start);
                        start = Position;
                        _ = field.Clear();
                    }
                    else
                    {
                        _ = field.Append(character);
                    }
                }
            }

            if (field.Length > 0)
            {
                HeaderField(result, field: field.ToString(), position: start);
            }
        }

        private void HeaderField(PoFile result, string field, TextSpan position)
        {
            int separator = field.IndexOf(':');
            if (separator <= 0)
            {
                throw Error("Expected a header name and a colon.", position: position);
            }

            string value = field[(separator + 1)..].Trim();
            switch (field[..separator].ToLowerInvariant())
            {
                case "language":
                    result.Language = value;
                    break;
                case "content-type":
                    string[] parts = (value.EndsWith(';') ? value[..^1] : value).Split(';', options: StringSplitOptions.TrimEntries);
                    if (parts.Length != 2 || !parts[0].Equals("text/plain", comparisonType: StringComparison.OrdinalIgnoreCase)
                        || parts[1].ToLowerInvariant() is not ("charset=utf-8" or "charset=\"utf-8\""))
                    {
                        throw Error("Expected text/plain with charset=UTF-8.", position: position);
                    }

                    result.ContentType = value;
                    break;
                case "x-openaow-form":
                    // A value that this version does not know would show codes or nothing, so the file is refused.
                    if (!value.Equals(PublicForm, comparisonType: StringComparison.OrdinalIgnoreCase))
                    {
                        throw Error($"Expected the form {PublicForm}.", position: position);
                    }

                    result.IsPublic = true;
                    break;
                case "plural-forms":
                    result.PluralForms = value;
                    result.PluralRule = PluralRule.Read(value);
                    break;
                default:
                    // Editors also write metadata such as the translator's name.
                    break;
            }
        }

        // The comment lines of one entry that the game does not read.
        private sealed class Comments
        {
            public List<string> Notes { get; } = [];
            public List<string> TextNotes { get; } = [];
            public StringBuilder Previous { get; } = new();
            public int PreviousLine { get; private set; }

            public bool Take(string line, int lineNumber)
            {
                if (line.Length == 0)
                {
                    return true;
                }

                switch (line.Length == 1 ? ' ' : line[1])
                {
                    case ':' or ',' or '~':
                        return false;
                    case '.':
                        TextNotes.Add(line[2..]);
                        return true;
                    case '|':
                        if (Previous.Length == 0)
                        {
                            PreviousLine = lineNumber;
                        }

                        _ = Previous.Append(line.AsSpan(2).TrimStart()).Append('\n');
                        return true;
                    default:
                        Notes.Add(line[1..]);
                        return true;
                }
            }
        }

        private bool At(string keyword)
            => _current is { } line && line.StartsWith(keyword, comparisonType: StringComparison.Ordinal)
                && line.Length > keyword.Length && line[keyword.Length] is ' ' or '\t';

        private string Field(string keyword) => string.Concat(Parts(keyword));

        private IEnumerable<string> Parts(string keyword)
        {
            yield return At(keyword)
                ? Unquote(_current![keyword.Length..].TrimStart())
                : throw Error($"Expected {keyword} and a quoted string.");
            Advance();
            while (_current?.StartsWith('"') == true)
            {
                yield return Unquote(_current);
                Advance();
            }
        }

        private string Unquote(string part)
        {
            if (part.Length < 2 || part[0] != '"' || part[^1] != '"')
            {
                throw Error("Expected a quoted string.");
            }

            StringBuilder value = new();
            for (int index = 1; index < part.Length - 1; index++)
            {
                char character = part[index];
                if (character == '"')
                {
                    throw Error("Unexpected quote inside a string.");
                }

                if (character == '\\')
                {
                    if (++index == part.Length - 1)
                    {
                        throw Error("Incomplete escape.");
                    }

                    character = part[index] switch
                    {
                        'a' => '\a',
                        'b' => '\b',
                        'f' => '\f',
                        'n' => '\n',
                        'r' => '\r',
                        't' => '\t',
                        'v' => '\v',
                        '"' => '"',
                        '\\' => '\\',
                        _ => throw Error("Unknown escape."),
                    };
                }

                _ = value.Append(character);
            }

            return value.ToString();
        }
    }
}
