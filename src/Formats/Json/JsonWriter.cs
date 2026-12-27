using System.Buffers;
using System.Globalization;
using System.Text;
using Aow.Formats.Mapping;

namespace Aow.Formats.Json;

/// <summary>
/// The canonical writer (own-formats.md 2.1): UTF-8 without a byte order mark, LF line ends,
/// two-space indentation, one member or item per line, empty containers as {} and [], and one
/// final LF. There are three exceptions. A list of numbers, booleans and names takes one line where
/// that line stays within 100 columns, and a longer one is filled into lines of up to 100 columns.
/// A string with white space in it is a text and not a name, so it keeps its own line. A row of a
/// map takes one line, and so does a kind of a legend, with compact values inside. The name of the
/// member says which list has rows. Strings escape quotes,
/// backslashes and controls with the short escapes for backspace, tab, LF, form feed and CR,
/// and lowercase \u escapes for other controls and U+007F to U+009F. Unpaired surrogates fail.
/// </summary>
public static class JsonWriter
{
    private const int LineWidth = 100;

    /// <summary>The characters that need no escape and no check: the printable ones of ASCII without the quote and the backslash.</summary>
    internal static SearchValues<char> PlainCharacters { get; } = SearchValues.Create(" !#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[]^_`abcdefghijklmnopqrstuvwxyz{|}~");

    // The members with a line for each row of a map, and the one with a picture for each player.
    private static readonly string[] s_rowMembers = [LevelDocument.Rows, LevelDocument.Viewed, LevelDocument.Cells, LevelDocument.Marks];

    public static byte[] ToUtf8(JsonValue value) => new UTF8Encoding(false, throwOnInvalidBytes: true).GetBytes(ToText(value));

    public static string ToText(JsonValue value)
    {
        StringBuilder builder = new();
        Write(builder, value, depth: 0, column: 0);
        _ = builder.Append('\n');
        return builder.ToString();
    }

    private static void Indent(StringBuilder builder, int depth) => builder.Append(' ', repeatCount: depth * 2);

    /// <summary>Writes a value whose first character stands at <paramref name="column"/>.</summary>
    private static void Write(StringBuilder builder, JsonValue value, int depth, int column, bool isPictures = false)
    {
        switch (value)
        {
            case JsonObject objectValue:
                if (objectValue.Members.Count == 0)
                {
                    _ = builder.Append("{}");
                    return;
                }
                _ = builder.Append("{\n");
                for (int index = 0; index < objectValue.Members.Count; index++)
                {
                    int lineStart = builder.Length;
                    Indent(builder, depth: depth + 1);
                    WriteString(builder, value: objectValue.Members[index].Name);
                    _ = builder.Append(": ");
                    JsonMember member = objectValue.Members[index];
                    if (member.Value is JsonArray { Items.Count: > 0 } rows && (s_rowMembers.Contains(member.Name) || isPictures))
                    {
                        WriteRows(builder, rows, depth: depth + 1);
                    }
                    else if (member is { Name: LevelDocument.Legend, Value: JsonObject { Members.Count: > 0 } legend })
                    {
                        WriteLegend(builder, legend, depth: depth + 1);
                    }
                    else if (member is { Name: LevelDocument.Explored, Value: JsonObject })
                    {
                        Write(builder, member.Value, depth: depth + 1, column: builder.Length - lineStart, isPictures: true);
                    }
                    else
                    {
                        Write(builder, member.Value, depth: depth + 1, column: builder.Length - lineStart);
                    }

                    _ = builder.Append(index + 1 < objectValue.Members.Count ? ",\n" : "\n");
                }
                Indent(builder, depth);
                _ = builder.Append('}');
                return;
            case JsonArray array:
                if (array.Items.Count == 0)
                {
                    _ = builder.Append("[]");
                    return;
                }
                if (array.Items.TrueForAll(IsWord))
                {
                    WriteWords(builder, array, depth, column);
                    return;
                }
                _ = builder.Append("[\n");
                for (int index = 0; index < array.Items.Count; index++)
                {
                    Indent(builder, depth: depth + 1);
                    Write(builder, value: array.Items[index], depth: depth + 1, column: (depth + 1) * 2);
                    _ = builder.Append(index + 1 < array.Items.Count ? ",\n" : "\n");
                }
                Indent(builder, depth);
                _ = builder.Append(']');
                return;
            default:
                WriteScalar(builder, value);
                return;
        }
    }

    private static bool IsWord(JsonValue value) => value switch
    {
        JsonObject or JsonArray => false,
        JsonString text => text.Value.Length != 0 && !HasWhiteSpace(text.Value),
        _ => true,
    };

    private static bool HasWhiteSpace(string text)
    {
        foreach (char character in text)
        {
            if (char.IsWhiteSpace(character))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A list of numbers and names on one line, or filled into lines where it is too long for one.</summary>
    private static void WriteWords(StringBuilder builder, JsonArray array, int depth, int column)
    {
        int start = builder.Length;
        int[] lengths = new int[array.Items.Count];
        _ = builder.Append('[');
        for (int index = 0; index < lengths.Length; index++)
        {
            _ = builder.Append(index == 0 ? "" : ", ");
            int wordStart = builder.Length;
            WriteScalar(builder, value: array.Items[index]);
            lengths[index] = builder.Length - wordStart;
        }

        // The brackets and the comma after the list belong to its line, and ", " joins the words.
        if (column + lengths.Sum(static length => length + 2) + 1 <= LineWidth)
        {
            _ = builder.Append(']');
            return;
        }

        ReadOnlySpan<char> words = builder.ToString(start + 1, length: builder.Length - start - 1);
        builder.Length = start + 1;
        int lineLength = LineWidth;
        for (int index = 0; index < lengths.Length; index++)
        {
            // Every word takes its comma, and all but the first of a line take a space before it.
            if (lineLength + lengths[index] + 2 > LineWidth)
            {
                _ = builder.Append('\n');
                Indent(builder, depth: depth + 1);
                lineLength = (depth + 1) * 2;
            }
            else
            {
                _ = builder.Append(' ');
                lineLength++;
            }

            bool isLast = index + 1 == lengths.Length;
            _ = builder.Append(words[..lengths[index]]).Append(isLast ? "" : ",");
            lineLength += lengths[index] + 1;
            words = isLast ? [] : words[(lengths[index] + 2)..];
        }

        _ = builder.Append('\n');
        Indent(builder, depth);
        _ = builder.Append(']');
    }

    private static void WriteRows(StringBuilder builder, JsonArray rows, int depth)
    {
        _ = builder.Append("[\n");
        for (int index = 0; index < rows.Items.Count; index++)
        {
            Indent(builder, depth: depth + 1);
            WriteCompact(builder, value: rows.Items[index]);
            _ = builder.Append(index + 1 < rows.Items.Count ? ",\n" : "\n");
        }
        Indent(builder, depth);
        _ = builder.Append(']');
    }

    private static void WriteLegend(StringBuilder builder, JsonObject legend, int depth)
    {
        _ = builder.Append("{\n");
        for (int index = 0; index < legend.Members.Count; index++)
        {
            Indent(builder, depth: depth + 1);
            WriteString(builder, value: legend.Members[index].Name);
            _ = builder.Append(": ");
            WriteCompact(builder, value: legend.Members[index].Value);
            _ = builder.Append(index + 1 < legend.Members.Count ? ",\n" : "\n");
        }
        Indent(builder, depth);
        _ = builder.Append('}');
    }

    /// <summary>
    /// One line with no space at all and no final LF: the minimal JSON of a recording line or a
    /// snapshot (issue 404). Scalars and strings are written as the canonical writer writes them.
    /// </summary>
    public static string ToMinimalText(JsonValue value)
    {
        StringBuilder builder = new();
        WriteMinimal(builder, value);
        return builder.ToString();
    }

    /// <summary>Appends the minimal JSON of <paramref name="value"/>, see <see cref="ToMinimalText"/>.</summary>
    public static void WriteMinimal(StringBuilder builder, JsonValue value)
    {
        switch (value)
        {
            case JsonObject objectValue:
                _ = builder.Append('{');
                for (int index = 0; index < objectValue.Members.Count; index++)
                {
                    if (index > 0)
                    {
                        _ = builder.Append(',');
                    }

                    WriteString(builder, value: objectValue.Members[index].Name);
                    _ = builder.Append(':');
                    WriteMinimal(builder, value: objectValue.Members[index].Value);
                }
                _ = builder.Append('}');
                return;
            case JsonArray array:
                _ = builder.Append('[');
                for (int index = 0; index < array.Items.Count; index++)
                {
                    if (index > 0)
                    {
                        _ = builder.Append(',');
                    }

                    WriteMinimal(builder, value: array.Items[index]);
                }
                _ = builder.Append(']');
                return;
            default:
                WriteScalar(builder, value);
                return;
        }
    }

    /// <summary>One line, one space after colons and commas.</summary>
    public static void WriteCompact(StringBuilder builder, JsonValue value)
    {
        switch (value)
        {
            case JsonObject objectValue:
                _ = builder.Append('{');
                for (int index = 0; index < objectValue.Members.Count; index++)
                {
                    if (index > 0)
                    {
                        _ = builder.Append(", ");
                    }

                    WriteString(builder, value: objectValue.Members[index].Name);
                    _ = builder.Append(": ");
                    WriteCompact(builder, objectValue.Members[index].Value);
                }
                _ = builder.Append('}');
                return;
            case JsonArray array:
                _ = builder.Append('[');
                for (int index = 0; index < array.Items.Count; index++)
                {
                    if (index > 0)
                    {
                        _ = builder.Append(", ");
                    }

                    WriteCompact(builder, value: array.Items[index]);
                }
                _ = builder.Append(']');
                return;
            default:
                WriteScalar(builder, value);
                return;
        }
    }

    private static void WriteScalar(StringBuilder builder, JsonValue value)
    {
        switch (value)
        {
            case JsonString text:
                WriteString(builder, text.Value);
                break;
            case JsonInteger integer:
                _ = builder.Append(integer.Value.ToString(CultureInfo.InvariantCulture));
                break;
            case JsonNumber number:
                _ = builder.Append(number.Text);
                break;
            case JsonBoolean boolean:
                _ = builder.Append(boolean.Value ? "true" : "false");
                break;
            case JsonNull:
                _ = builder.Append("null");
                break;
            default:
                throw new InvalidOperationException($"Unknown JSON value {value.GetType().Name}");
        }
    }

    public static void WriteString(StringBuilder builder, string value)
    {
        // Nearly every string is a name or a plain text, and it stands as it is.
        if (!value.AsSpan().ContainsAnyExcept(PlainCharacters))
        {
            _ = builder.Append('"').Append(value).Append('"');
            return;
        }

        _ = builder.Append('"');
        for (int characterIndex = 0; characterIndex < value.Length; characterIndex++)
        {
            char character = value[characterIndex];
            switch (character)
            {
                case '"': _ = builder.Append("\\\""); break;
                case '\\': _ = builder.Append("\\\\"); break;
                case '\b': _ = builder.Append("\\b"); break;
                case '\t': _ = builder.Append("\\t"); break;
                case '\n': _ = builder.Append("\\n"); break;
                case '\f': _ = builder.Append("\\f"); break;
                case '\r': _ = builder.Append("\\r"); break;
                default:
                    if (character is < ' ' or (>= '\u007f' and <= '\u009f'))
                    {
                        _ = builder.Append("\\u").Append(((int)character).ToString("x4", provider: CultureInfo.InvariantCulture));
                    }
                    else if (char.IsHighSurrogate(character) && characterIndex + 1 < value.Length && char.IsLowSurrogate(value[characterIndex + 1]))
                    {
                        _ = builder.Append(character).Append(value[characterIndex + 1]);
                        characterIndex++;
                    }
                    else
                    {
                        _ = char.IsSurrogate(character)
                            ? throw new ConversionException(new FormatDiagnostic(Codes.Surrogate, Message: "A string holds an unpaired surrogate."))
                            : builder.Append(character);
                    }

                    break;
            }
        }
        _ = builder.Append('"');
    }
}
