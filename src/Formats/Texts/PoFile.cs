using System.Collections.Immutable;
using System.Text;
using Aow.Rtl.Localize;

namespace Aow.Formats.Texts;

/// <summary>A working PO file. Plural forms are kept as data until the game selects them.</summary>
public sealed class PoFile
{
    public string? Language { get; private set; }
    public string? ContentType { get; private set; }
    public string? PluralForms { get; private set; }
    public ImmutableArray<TextEntry> Entries { get; private set; }

    public static PoFile Read(Stream stream, string file)
    {
        using MemoryStream copy = new();
        stream.CopyTo(copy);
        return new Reader(copy.ToArray(), file: file).Read();
    }

    private sealed class Reader(byte[] bytes, string file)
    {
        private static readonly UTF8Encoding s_utf8 = new(false, throwOnInvalidBytes: true);
        private int _offset;
        private int _line;
        private int _start;
        private int _nextStart;
        private string? _current;

        private TextSpan Position => new(_start, Line: _line, Column: 1);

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
            Advance();
            bool first = true;
            while (_current is not null)
            {
                List<string> references = [];
                List<string> flags = [];
                while (_current is "" || _current?.StartsWith('#') == true)
                {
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
                        references.Clear();
                        flags.Clear();
                    }

                    Advance();
                }

                if (_current is null)
                {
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

                    Header(result);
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
                        Plural: plural, PluralTranslations: [.. translations], Line: start.Line));
                }
                else
                {
                    entries.Add(new(text, Translation: Field("msgstr"), References: [.. references], Flags: [.. flags], Label: label, Line: start.Line));
                }

                first = false;
            }

            result.Entries = [.. entries];
            return result;
        }

        private void Header(PoFile result)
        {
            StringBuilder field = new();
            TextSpan start = Position;
            foreach (string part in Parts("msgstr"))
            {
                if (field.Length == 0)
                {
                    start = Position;
                }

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
                case "plural-forms":
                    result.PluralForms = value;
                    break;
                default:
                    // Editors also write metadata such as the translator's name.
                    break;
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
