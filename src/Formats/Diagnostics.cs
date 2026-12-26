using System.Text;

namespace Aow.Formats;

/// <summary>A location in a JSON text: zero-based character offset, one-based line and column.</summary>
public readonly record struct TextSpan(int Offset, int Line, int Column)
{
    public bool IsKnown => Line > 0;
}

/// <summary>
/// One diagnostic, shared by the converter, the game and the logs (own-formats.md 2.8). A text
/// location carries line and column, a binary location carries a byte offset and the profile,
/// never a line number.
/// </summary>
public sealed record FormatDiagnostic(string Code, string Message)
{
    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("FormatDiagnostic does not support identity hashing on the game thread (issue 417).");

    public string? File { get; init; }
    public string? Path { get; init; }
    public TextSpan Span { get; init; }
    public long? Offset { get; init; }
    public string? Profile { get; init; }
    public string? Value { get; init; }
    public string? Constraint { get; init; }
    public bool Decompressed { get; init; }

    public override string ToString()
    {
        StringBuilder head = new();
        _ = head.Append(File ?? "<input>");
        if (Span.IsKnown)
        {
            _ = head.Append(':').Append(Span.Line).Append(':').Append(Span.Column);
        }
        else if (Offset is long offset)
        {
            _ = head.Append(":0x").Append(offset.ToString("x", provider: System.Globalization.CultureInfo.InvariantCulture));
        }

        if (Decompressed)
        {
            _ = head.Append(" (decompressed)");
        }

        _ = head.Append(' ').Append(Code);
        if (Path is not null)
        {
            _ = head.Append(' ').Append(Path);
        }

        if (Profile is not null && Offset is not null)
        {
            _ = head.Append(" [").Append(Profile).Append(']');
        }

        StringBuilder text = new StringBuilder(head.ToString()).Append('\n').Append(Message);
        if (Value is not null)
        {
            _ = text.Append(" Value: ").Append(Value).Append('.');
        }

        if (Constraint is not null)
        {
            _ = text.Append(" Constraint: ").Append(Constraint).Append('.');
        }

        return text.ToString();
    }

    /// <summary>
    /// The sentence a player reads. A stored file path is left out of it, and so is a longer path
    /// that ends with that name. Empty quotes left behind are left out too. The member path and
    /// the refused value stay. The log keeps the file path and the code. An empty result says the
    /// file was not read.
    /// </summary>
    public string PlayerSentence()
    {
        string sentence = Clean(Message);
        if (sentence.Length == 0)
        {
            sentence = "The file was not read.";
        }

        string location = Clean(Path ?? "");
        if (location.Length > 0 && !sentence.Contains(location, comparisonType: StringComparison.Ordinal))
        {
            sentence = $"{sentence} {location}.";
        }

        string stored = Clean(Value ?? "");
        if (stored.Length > 0)
        {
            sentence = $"{sentence} Value: {stored}.";
        }

        return sentence;
    }

    private string Clean(string text)
    {
        if (File is { Length: > 0 } file)
        {
            text = RemoveLongerPaths(text, stored: file);
            text = RemoveStored(text, stored: file);
            text = text.Replace("''", newValue: "", comparisonType: StringComparison.Ordinal);
            text = text.Replace("\"\"", newValue: "", comparisonType: StringComparison.Ordinal);
        }

        return Collapse(text).Trim().TrimEnd(':').Trim();
    }

    private static string RemoveStored(string sentence, string stored)
    {
        sentence = RemoveExact(sentence, path: stored);
        string slashed = stored.Replace('\\', '/');
        if (!string.Equals(slashed, stored, comparisonType: StringComparison.Ordinal))
        {
            sentence = RemoveExact(sentence, path: slashed);
        }

        string backslashed = stored.Replace('/', '\\');
        if (!string.Equals(backslashed, stored, comparisonType: StringComparison.Ordinal))
        {
            sentence = RemoveExact(sentence, path: backslashed);
        }

        return sentence;
    }

    private static string RemoveExact(string sentence, string path)
        => path.Length == 0 ? sentence : sentence.Replace(path, newValue: "", comparisonType: StringComparison.OrdinalIgnoreCase);

    private static string RemoveLongerPaths(string sentence, string stored)
    {
        string segment = LastSegment(stored);
        if (segment.Length == 0)
        {
            return sentence;
        }

        StringBuilder result = new();
        int index = 0;
        while (index < sentence.Length)
        {
            int found = sentence.IndexOf(segment, startIndex: index, comparisonType: StringComparison.OrdinalIgnoreCase);
            if (found < 0)
            {
                _ = result.Append(sentence.AsSpan(index));
                break;
            }

            int start = PathStart(sentence, nameAt: found);
            bool boundary = found == start || sentence[found - 1] is '\\' or '/';
            bool hasSeparator = false;
            for (int i = start; i < found; i++)
            {
                if (sentence[i] is '\\' or '/')
                {
                    hasSeparator = true;
                    break;
                }
            }

            if (hasSeparator && boundary)
            {
                _ = result.Append(sentence.AsSpan(index, length: start - index));
                index = found + segment.Length;
            }
            else
            {
                _ = result.Append(sentence.AsSpan(index, length: found + segment.Length - index));
                index = found + segment.Length;
            }
        }

        return result.ToString();
    }

    private static int PathStart(string sentence, int nameAt)
    {
        int start = nameAt;
        while (start > 0)
        {
            char previous = sentence[start - 1];
            if (previous is ' ' or '\t' or '\r' or '\n' or '\'' or '"')
            {
                break;
            }

            start--;
        }

        return start;
    }

    private static string LastSegment(string stored)
    {
        int slash = stored.LastIndexOf('\\');
        int slashOther = stored.LastIndexOf('/');
        int cut = Math.Max(slash, slashOther);
        return cut < 0 ? stored : stored[(cut + 1)..];
    }

    private static string Collapse(string sentence)
    {
        while (sentence.Contains("  ", comparisonType: StringComparison.Ordinal))
        {
            sentence = sentence.Replace("  ", newValue: " ", comparisonType: StringComparison.Ordinal);
        }

        return sentence.Replace(" .", newValue: ".", comparisonType: StringComparison.Ordinal)
            .Replace(" :", newValue: ":", comparisonType: StringComparison.Ordinal);
    }
}

/// <summary>The stable diagnostic codes.</summary>
public static class Codes
{
    public const string Syntax = "E_SYNTAX";
    public const string Utf8 = "E_UTF8";
    public const string Duplicate = "E_DUPLICATE";
    public const string Number = "E_NUMBER";
    public const string Surrogate = "E_SURROGATE";
    public const string Limit = "E_LIMIT";
    public const string Format = "E_FORMAT";
    public const string Version = "E_VERSION";
    public const string Kind = "E_KIND";
    public const string Profile = "E_PROFILE";
    public const string UnknownMember = "E_UNKNOWN_MEMBER";
    public const string ReservedMember = "E_RESERVED_MEMBER";
    public const string MissingMember = "E_MISSING_MEMBER";
    public const string Type = "E_TYPE";
    public const string Range = "E_RANGE";
    public const string Text = "E_TEXT";
    public const string UnknownClass = "E_UNKNOWN_CLASS";
    public const string ClassFamily = "E_CLASS_FAMILY";
    public const string UnknownProperty = "E_UNKNOWN_PROPERTY";
    public const string Slot = "E_SLOT";
    public const string Dimensions = "E_DIMENSIONS";
    public const string Computed = "E_COMPUTED";
    public const string Layout = "E_LAYOUT";
    public const string Legend = "E_LEGEND";
    public const string Corrupt = "E_CORRUPT";
    public const string Truncated = "E_TRUNCATED";
    public const string Checksum = "E_CHECKSUM";
    public const string Compression = "E_COMPRESSION";
    public const string Unrepresentable = "E_UNREPRESENTABLE";
    public const string Reference = "E_REFERENCE";
    public const string Required = "E_REQUIRED";
    public const string OriginalRoundTripDiffers = "E_G1";
    public const string Case = "E_CASE";
    public const string Mapping = "E_MAPPING";
    public const string LegacyShape = "E_LEGACY_SHAPE";
    public const string Output = "E_OUTPUT";
    public const string Unknown = "E_UNKNOWN_FORMAT";
}

/// <summary>A conversion failure. It carries the diagnostic and leaves no partial result.</summary>
public sealed class ConversionException(FormatDiagnostic diagnostic) : Exception(diagnostic.ToString())
{
    public FormatDiagnostic Diagnostic { get; } = diagnostic;
}
