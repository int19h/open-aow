using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;
using Aow.Rtl.Host;

namespace Aow.Formats;

/// <summary>A location in a JSON text: zero-based character offset, one-based line and column.</summary>
public readonly record struct TextSpan(int Offset, int Line, int Column)
{
    public bool IsKnown => Line > 0;
}

/// <summary>Why a file was not read or written, when the reason is not in its content.</summary>
public enum FileFailure
{
    None,
    GameFiles,
    Program,
    Reading,
    Writing,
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

    /// <summary>With <see cref="Reason"/>, for a host that makes the sentence in the language of the player.</summary>
    public FileFailure Failure { get; init; }

    /// <summary>The damaged game files, or the message of the system or the program. The message holds it too. Without it the message is the reason.</summary>
    public string? Reason { get; init; }

    /// <summary>The kind of the system error behind <see cref="Reason"/>, for a host that does not show the message of the system.</summary>
    public SystemFailure SystemFailure { get; init; }

    /// <summary>The paths in <see cref="Reason"/> for <see cref="FileFailure.GameFiles"/>, one by one.</summary>
    public ImmutableArray<string> DamagedFiles { get; init; } = [];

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
    /// The sentence a player of the English game reads. The member path and the refused value stay. The file path is
    /// left out where the message is made. The log keeps the file path and the code. An empty
    /// message says the file was not read.
    /// </summary>
    public string PlayerSentence()
    {
        string sentence = Message.Length > 0 ? Message : "The file was not read.";
        if (Path is { Length: > 0 } path && !sentence.Contains(path, comparisonType: StringComparison.Ordinal))
        {
            sentence = $"{sentence} {path}.";
        }

        if (Value is { Length: > 0 } value)
        {
            sentence = $"{sentence} Value: {value}.";
        }

        return sentence;
    }

    /// <summary>
    /// The text of a system error with the file path left out. A quoted path is left out, and so is
    /// <paramref name="fileName"/> when that pattern does not match. An empty result says the file
    /// is not there.
    /// </summary>
    public static string WithoutPath(Exception error, string fileName)
    {
        string text = Regex.Replace(error.Message, pattern: "( :)? '.*'", replacement: "");
        text = StripKnown(text, fileName: fileName);
        text = text.Replace("''", newValue: "", comparisonType: StringComparison.Ordinal);
        text = text.Replace("\"\"", newValue: "", comparisonType: StringComparison.Ordinal);
        text = text.Replace(" .", newValue: ".", comparisonType: StringComparison.Ordinal);
        text = text.Trim().TrimEnd(':').Trim();
        return text.Length == 0 ? "The file is not there." : text;
    }

    private static string StripKnown(string text, string fileName)
    {
        if (fileName.Length == 0)
        {
            return text;
        }

        text = text.Replace(fileName, newValue: "", comparisonType: StringComparison.OrdinalIgnoreCase);
        string slashed = fileName.Replace('\\', '/');
        if (!string.Equals(slashed, fileName, comparisonType: StringComparison.Ordinal))
        {
            text = text.Replace(slashed, newValue: "", comparisonType: StringComparison.OrdinalIgnoreCase);
        }

        string backslashed = fileName.Replace('/', '\\');
        if (!string.Equals(backslashed, fileName, comparisonType: StringComparison.Ordinal))
        {
            text = text.Replace(backslashed, newValue: "", comparisonType: StringComparison.OrdinalIgnoreCase);
        }

        return text;
    }
}

/// <summary>The stable diagnostic codes.</summary>
public static class Codes
{
    public const string Syntax = "E_SYNTAX";
    public const string Utf8 = "E_UTF8";
    public const string Po = "E_PO";
    public const string Duplicate = "E_DUPLICATE";
    public const string Number = "E_NUMBER";
    public const string Surrogate = "E_SURROGATE";
    public const string Limit = "E_LIMIT";
    public const string Format = "E_FORMAT";
    public const string Version = "E_VERSION";
    public const string Kind = "E_KIND";
    public const string Profile = "E_PROFILE";
    public const string UnknownMember = "E_UNKNOWN_MEMBER";
    public const string UnknownName = "E_UNKNOWN_NAME";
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
