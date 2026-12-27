using Aow.Rtl;
using Aow.Rtl.Host;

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
        => GameReadFailures.StartAny || GameDataImporter.NamesGameFile(error, playerFolder: playerFolder)
            ? FailedStartMessage()
            : "The game did not start.\n\n" + error.Message + "\n\nThe game files can be added again at the next start if they are the cause.";

    /// <summary>The desktop sentence after the engine is up and a game file from this start did not read.</summary>
    public static string DamagedFiles()
        => "The game files are damaged or incomplete: " + GameReadFailures.StartText + ".";

    /// <summary>The desktop message, or null when every game file of this start read.</summary>
    public static string? DesktopDamagedFiles()
        => GameReadFailures.StartAny ? DamagedFiles() : null;

    /// <summary>
    /// The text of the desktop outer catch, or null when this run is not playing or the start
    /// recorded no game file. A test calls this and does not open a window.
    /// </summary>
    public static string? DesktopOuterMessage(bool playing)
        => playing ? DesktopDamagedFiles() : null;

    /// <summary>
    /// One late game file, after the host has asked. Pictures and texts name the kind of file.
    /// On a phone the same message says the next start offers the files again.
    /// </summary>
    public static string LateFile(string fileName, bool offerAgain)
    {
        string bare = Bare(fileName);
        string message = Missing(bare) is { Length: > 0 } missing
            ? $"The game file {bare} is damaged. Its {missing} are missing."
            : $"The game file {bare} is damaged.";
        return offerAgain ? message + "\n\nThe next start offers to add the game files again." : message;
    }

    /// <summary>
    /// The files that waited for one frame. One file keeps its own sentence. A group of picture
    /// files lists each name and says that their pictures are missing. Any other group says only
    /// that the files are damaged. On a phone the same message says the next start offers the files again.
    /// </summary>
    public static string LateFiles(IReadOnlyList<string> fileNames, bool offerAgain)
    {
        if (fileNames.Count <= 1)
        {
            return fileNames.Count == 0 ? "" : LateFile(fileNames[0], offerAgain: offerAgain);
        }

        string listed = Listed(fileNames);
        string group = AllPictures(fileNames)
            ? $"The game files {listed} are damaged. Their pictures are missing."
            : $"The game files {listed} are damaged.";
        return offerAgain ? group + "\n\nThe next start offers to add the game files again." : group;
    }

    /// <summary>
    /// After the host ask, the game files that wait for a frame are one message. A phone writes
    /// the reimport mark once for that message. A player file is not a game file and writes no mark.
    /// </summary>
    public static void WatchLateFiles(string gameFolder, bool offerAgain)
    {
        GameReadFailures.HandOver(names =>
        {
            List<string> game = [];
            foreach (string name in names)
            {
                if (!GameReadFailures.IsPlayerFile(name))
                {
                    game.Add(name);
                }
            }

            if (game.Count == 0)
            {
                return;
            }

            if (offerAgain)
            {
                try
                {
                    GameDataImporter.OfferAgain(gameFolder);
                }
                catch (Exception write) when (write is IOException or UnauthorizedAccessException)
                {
                    HostLog.HostError(RtlHost.Logger, error: write, location: "ImportScreenText.WatchLateFiles");
                }
            }

            LegacyApplication.ShowMessage(LateFiles(game, offerAgain: offerAgain));
        });
    }

    /// <summary>
    /// The phone stop after the engine is up and a game file did not read. The mark asks again on
    /// the next start. A null result means the start continues into the frame loop.
    /// </summary>
    public static string? DamagedStart(string gameFolder)
    {
        if (!GameReadFailures.StartAny)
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

    private static string Missing(string bare)
        => bare.EndsWith(".mld", comparisonType: StringComparison.OrdinalIgnoreCase) ? "texts"
        : bare.EndsWith(".ilb", comparisonType: StringComparison.OrdinalIgnoreCase) ? "pictures" : "";

    private static string Bare(string fileName)
    {
        int slash = fileName.LastIndexOf('\\');
        int slashOther = fileName.LastIndexOf('/');
        int cut = Math.Max(slash, slashOther);
        return cut < 0 ? fileName : fileName[(cut + 1)..];
    }

    private static bool AllPictures(IReadOnlyList<string> fileNames)
    {
        foreach (string name in fileNames)
        {
            if (!Bare(name).EndsWith(".ilb", comparisonType: StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    private static string Listed(IReadOnlyList<string> fileNames)
    {
        string[] bare = new string[fileNames.Count];
        for (int i = 0; i < fileNames.Count; i++)
        {
            bare[i] = Bare(fileNames[i]);
        }

        return string.Join(", ", values: bare[..^1]) + " and " + bare[^1];
    }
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
