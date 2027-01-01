using Aow.Formats;
using Aow.Formats.Tree;
using Aow.Game.Saves;
using Aow.Rtl;
using Aow.Rtl.Host;
using Aow.Rtl.Localize;

namespace Aow.Game.Text;

/// <summary>
/// The sentences for a file that the game cannot read or write. Aow.Formats gives a code and the values. Its own sentence is
/// English and names the exact rule, so the English game shows that one. Another language has one sentence for each
/// group of codes, with the place and the value behind it. The log always has the code and the English sentence.
/// A phone shows no path that its player cannot open, and this is the one place that leaves it out.
/// </summary>
[PortTexts]
internal static class FileErrorText
{
    internal const string NotRead = "The file was not read.";

    // The reason is the message of the system or of the program. The game does not translate it.
    internal const string CannotBeRead = "The file cannot be read: %0:s";
    internal const string CannotBeWritten = "The file cannot be written: %0:s";
    internal const string ProgramFailed = "The program failed to read the file: %0:s";
    internal const string GameFilesDamaged = "The game files are damaged or incomplete: %0:s. The save was not read.";

    // A phone shows these when the message of the system says no more than the sentence. That message has a path in it.
    internal const string ReadFailed = "The file cannot be read.";
    internal const string WriteFailed = "The file cannot be written.";
    internal const string ProgramReadFailed = "The program failed to read the file.";

    internal const string TextHasError = "The text of the file has an error.";
    internal const string Damaged = "The file is damaged or incomplete.";
    internal const string OtherKind = "The file is not of the kind that the game opens here.";
    internal const string OtherVersion = "The file comes from another version of the game.";
    internal const string TooLarge = "The file or a part of it is too large.";
    internal const string UnknownEntry = "The file has an entry that the game does not know.";
    internal const string MissingEntry = "The file does not have an entry that the game needs.";
    internal const string WrongValue = "The file has a value that is not allowed.";
    internal const string NotStorable = "This cannot be stored in the file.";
    internal const string Value = "Value: %0:s.";

    /// <summary>The sentence in the language of the running game.</summary>
    public static string Sentence(FormatDiagnostic? diagnostic, string unknown = NotRead)
    {
        if (diagnostic?.PlayerSentence() is not { Length: > 0 } english)
        {
            return PortMessage.Translate(unknown);
        }

        // These are whole sentences of the port.
        if (english is PortText.NoHumanPlayer or PortText.CampaignWithoutMap or PortText.CampaignMapRefused)
        {
            return PortMessage.Translate(english);
        }

        string text = TextOf(diagnostic);
        bool isOpen = RtlHost.PlayerSeesFiles;
        if (PortMessage.Translate(text) == text && (isOpen || diagnostic is { Failure: FileFailure.None, SystemFailure: SystemFailure.None }))
        {
            return PlayerFiles.WithoutFolders(english, file: diagnostic.File);
        }

        string sentence = isOpen ? PortMessage.Format(text, arguments: [diagnostic.Reason ?? diagnostic.Message]) : PhoneSentence(diagnostic, text: text);
        if (diagnostic.Path is { Length: > 0 } path)
        {
            sentence = $"{sentence} {path}.";
        }

        return diagnostic.Value is { Length: > 0 } value ? $"{sentence} {PortMessage.Format(Value, arguments: [value])}" : sentence;
    }

    /// <summary>The reason of an error that has no file of its own. The caller writes the error to the log.</summary>
    public static string Reason(Exception error) => (RtlHost.PlayerSeesFiles, error) switch
    {
        (false, GameFileErrorException refused) => Sentence(refused.Record.Report.Error),
        (false, ConversionException conversion) => Sentence(conversion.Diagnostic),
        _ => PlayerFiles.Reason(error),
    };

    /// <summary>Why a load went on without an object. The caller writes the object and its error to the log.</summary>
    /// <param name="dropped">The object.</param>
    /// <param name="hasPlace">Whether the sentence names the place of the object in the file.</param>
    public static string Reason(DroppedObject dropped, bool hasPlace = true)
        => dropped.Error is ConversionException conversion ? Sentence(hasPlace ? conversion.Diagnostic : conversion.Diagnostic with { Path = null })
            : RtlHost.PlayerSeesFiles || SystemFailures.Of(dropped.Error) is SystemFailure.None ? PlayerFiles.WithoutFolders(dropped.Message)
            : PlayerFiles.Reason(dropped.Error);

    // The message of the system has the path of the file in it, so its kind takes the place of that message. The
    // diagnostic has the names of the game files one by one.
    private static string PhoneSentence(FormatDiagnostic diagnostic, string text)
    {
        // A system error is no damage of the file, whatever the code says.
        text = diagnostic is { Failure: FileFailure.None, SystemFailure: not SystemFailure.None } ? CannotBeRead : text;
        string reason = diagnostic.Failure == FileFailure.GameFiles
            ? string.Join(", ", values: diagnostic.DamagedFiles.Select(PlayerFiles.ShownName))
            : diagnostic.SystemFailure != SystemFailure.None
                ? PlayerFiles.Reason(diagnostic.SystemFailure, other: "")
                : PlayerFiles.WithoutFolders(diagnostic.Reason ?? diagnostic.Message, file: diagnostic.File);
        string shown = (text, reason) switch
        {
            (CannotBeRead, "") => ReadFailed,
            (CannotBeWritten, "") => WriteFailed,
            (ProgramFailed, "") => ProgramReadFailed,
            _ => text,
        };
        return PortMessage.Format(shown, arguments: [reason]);
    }

    internal static string TextOf(FormatDiagnostic diagnostic) => diagnostic.Failure switch
    {
        FileFailure.GameFiles => GameFilesDamaged,
        FileFailure.Program => ProgramFailed,
        FileFailure.Reading => CannotBeRead,
        FileFailure.Writing => CannotBeWritten,
        FileFailure.None or _ => diagnostic.Code switch
        {
            Codes.Syntax or Codes.Utf8 or Codes.Duplicate or Codes.Number or Codes.Surrogate or Codes.Po => TextHasError,
            Codes.Corrupt or Codes.Truncated or Codes.Checksum or Codes.Compression or Codes.Layout => Damaged,
            Codes.Format or Codes.Kind or Codes.Profile or Codes.Unknown => OtherKind,
            Codes.Version or Codes.LegacyShape => OtherVersion,
            Codes.Limit => TooLarge,
            Codes.UnknownMember or Codes.UnknownName or Codes.ReservedMember or Codes.UnknownClass or Codes.UnknownProperty or Codes.Case => UnknownEntry,
            // The program registers each mapping, so the file is not at fault.
            Codes.Mapping => ProgramFailed,
            Codes.MissingMember or Codes.Required or Codes.Reference => MissingEntry,
            Codes.Type or Codes.Range or Codes.Text or Codes.ClassFamily or Codes.Slot or Codes.Dimensions or Codes.Computed or Codes.Legend => WrongValue,
            Codes.Unrepresentable or Codes.OriginalRoundTripDiffers or Codes.Output => NotStorable,
            _ => NotRead,
        },
    };
}
