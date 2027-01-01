using System.Globalization;

namespace Aow.Platform;

/// <summary>The seat that another program plays and the folder of the exchange (deviations.md section 363), from the command line. Both hosts take the same switches.</summary>
/// <param name="WaitLimit">How long the seat waits for replies on one day, or null without a limit.</param>
/// <param name="LastDay">The day after which the match ends with a score, or null without a limit.</param>
public sealed record SeatRequest(int Seat, string Directory, TimeSpan? WaitLimit, int? LastDay = null)
{
    public const string SeatSwitch = "--model-seat";
    public const string FilesSwitch = "--model-files";
    public const string WaitSwitch = "--model-wait";
    public const string LastDaySwitch = "--model-last-day";
    public const string Usage = $"[{SeatSwitch} NUMBER {FilesSwitch} FOLDER [{WaitSwitch} SECONDS] [{LastDaySwitch} DAY]]";
    public const string NeedsBoth = $"{SeatSwitch} takes the number of a player from 1 to 12 and needs {FilesSwitch} with a folder.";
    public const string NeedsSeconds = $"{WaitSwitch} takes a whole number of seconds, 0 for no limit, and needs {SeatSwitch}.";
    public const string NeedsDay = $"{LastDaySwitch} takes the number of a day from 1 on and needs {SeatSwitch}.";

    /// <summary>How long the window waits on one day when the command line does not say.</summary>
    public static TimeSpan DefaultWaitLimit { get; } = TimeSpan.FromSeconds(15);

    public FileSeatExchange CreateExchange() => new(Directory);

    /// <summary>The request of the values of the command line, or null when all are absent.</summary>
    /// <param name="defaultWaitLimit">The limit of the host when no value says one.</param>
    public static SeatRequest? From(string? seat, string? directory, string? waitSeconds, TimeSpan? defaultWaitLimit, string? lastDay = null)
        => seat is null && directory is null
            ? waitSeconds is not null ? throw new ArgumentException(NeedsSeconds) : lastDay is not null ? throw new ArgumentException(NeedsDay) : null
            : int.TryParse(seat, style: NumberStyles.None, provider: CultureInfo.InvariantCulture, result: out int number) && number is >= 1 and <= 12 && directory is { Length: > 0 }
            ? new SeatRequest(number, Directory: Path.GetFullPath(directory), WaitLimit: waitSeconds is null ? defaultWaitLimit : ToLimit(waitSeconds), LastDay: lastDay is null ? null : ToDay(lastDay))
            : throw new ArgumentException(NeedsBoth);

    private static int ToDay(string day)
        => int.TryParse(day, style: NumberStyles.None, provider: CultureInfo.InvariantCulture, result: out int number) && number >= 1 ? number : throw new ArgumentException(NeedsDay);

    private static TimeSpan? ToLimit(string seconds)
        => int.TryParse(seconds, style: NumberStyles.None, provider: CultureInfo.InvariantCulture, result: out int count)
            ? count == 0 ? null : TimeSpan.FromSeconds(count)
            : throw new ArgumentException(NeedsSeconds);

    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatRequest does not support identity hashing on the game thread (issue 417).");
}
