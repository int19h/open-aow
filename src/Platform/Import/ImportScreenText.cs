using Aow.Formats;
using Aow.Rtl;

namespace Aow.Platform.Import;

/// <summary>The words of the screen that asks for the game files, the same on every phone.</summary>
public static class ImportScreenText
{
    public const string Title = "Add the game files";

    public const string TitleAgain = "Add the game files again";

    public const string DamagedLead = "The game files on this device are damaged or incomplete. Your saved games are kept.";

    public const string Incomplete = "The copy of the game is not complete.";

    public const string DamagedCopy = "This copy of the game is damaged. Download or copy it again.";

    public const string FailedStartEnding = "Open OpenAoW again to add the game files again. Your saved games are kept.";

    public const string ExplanationLead =
        """
        OpenAoW plays the original game and needs its files. Choose one of these:

        •  the Windows installer from GOG, setup_age_of_wonders_….exe
        •  a zip file of an installed game
        """;

    public const string Explanation = ExplanationLead + "\n\nOpenAoW unpacks the file into its own storage. You can delete the file afterwards.";

    public const string Choose = "Choose File…";

    public static string TitleFor(MobileStart mode) => mode == MobileStart.ImportAfterDamage ? TitleAgain : Title;

    public static string ExplanationFor(MobileStart mode, string? refusal = null)
    {
        // A message already says what is wrong. The unpack paragraph is the one that pushes Choose File off a phone.
        string body = mode is MobileStart.ImportAfterDamage or MobileStart.ImportIncomplete ? ExplanationLead : Explanation;
        return mode == MobileStart.ImportAfterDamage
            ? DamagedLead + "\n\n" + body
            : mode == MobileStart.ImportIncomplete ? (refusal ?? Incomplete) + "\n\n" + body : body;
    }

    public static string FailedStartMessage() => "The Age of Wonders game files cannot be read.\n\n" + FailedStartEnding;

    /// <summary>
    /// The message of a start that failed before the first frame. A named game file, or a file the
    /// recorder holds, blames the game files. Every other failure names the error and still says
    /// the files can be added again.
    /// </summary>
    public static string FailedStartMessage(Exception error, string playerFolder)
        => GameReadFailures.Any || GameDataImporter.NamesGameFile(error, playerFolder: playerFolder)
            ? FailedStartMessage()
            : "The game did not start.\n\n" + error.Message + "\n\nThe game files can be added again at the next start if they are the cause.";

    /// <summary>The desktop sentence after the engine is up and a game file did not read.</summary>
    public static string DamagedFiles()
        => "The game files are damaged or incomplete: " + GameReadFailures.Text + ".";

    /// <summary>The desktop message, or null when every game file read.</summary>
    public static string? DesktopDamagedFiles()
        => GameReadFailures.Any ? DamagedFiles() : null;

    /// <summary>
    /// The phone stop after the engine is up and a game file did not read. The mark asks again on
    /// the next start. A null result means the start continues into the frame loop.
    /// </summary>
    public static string? DamagedStart(string gameFolder)
    {
        if (!GameReadFailures.Any)
        {
            return null;
        }

        try
        {
            GameDataImporter.OfferAgain(gameFolder);
        }
        catch (Exception write) when (write is IOException or UnauthorizedAccessException)
        {
            HostLog.HostError(RtlHost.Logger, error: write, location: "ImportScreenText.DamagedStart");
        }

        return FailedStartMessage();
    }

    public static string Failure(Exception error) => error is GameImportException ? error.Message : $"The import failed.\n\n{error.Message}";
}

/// <summary>What the phone does after it asks whether the game can start.</summary>
public enum MobileStart
{
    Play,
    Import,
    ImportAfterDamage,
    ImportIncomplete,
    ImportDamaged,
}
