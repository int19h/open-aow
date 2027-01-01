using System.Globalization;

namespace Aow.Platform;

/// <summary>The seat that another program plays and the folder of the exchange (deviations.md section 363), from the command line. Both hosts take the same two switches.</summary>
public sealed record SeatRequest(int Seat, string Directory)
{
    public const string SeatSwitch = "--model-seat";
    public const string FilesSwitch = "--model-files";
    public const string Usage = $"[{SeatSwitch} NUMBER {FilesSwitch} FOLDER]";
    public const string NeedsBoth = $"{SeatSwitch} takes the number of a player from 1 to 12 and needs {FilesSwitch} with a folder.";

    public FileSeatExchange CreateExchange() => new(Directory);

    /// <summary>The request of two values of the command line, or null when both are absent.</summary>
    public static SeatRequest? From(string? seat, string? directory)
        => seat is null && directory is null
            ? null
            : int.TryParse(seat, style: NumberStyles.None, provider: CultureInfo.InvariantCulture, result: out int number) && number is >= 1 and <= 12 && directory is { Length: > 0 }
            ? new SeatRequest(number, Directory: Path.GetFullPath(directory))
            : throw new ArgumentException(NeedsBoth);

    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatRequest does not support identity hashing on the game thread (issue 417).");
}
