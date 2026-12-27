using Aow.Game.Saves;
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

    /// <summary>A start that failed before any file was recorded. The phone still offers the files again.</summary>
    public static string FailedStartMessage(Exception error)
        => DidNotStart(error) + "\n\nThe game files can be added again at the next start if they are the cause.";

    /// <summary>The desktop sentence after the engine is up and a game file from this start did not read.</summary>
    public static string DamagedFiles()
        => "The game files are damaged or incomplete: " + GameReadFailures.StartText + ".";

    /// <summary>The desktop message when this start recorded a file, or null when it recorded none.</summary>
    public static string? DesktopDamagedFiles()
    {
        if (!GameReadFailures.StartAny)
        {
            return null;
        }

        string files = GameReadFailures.StartHasGameFile ? DamagedFiles() : "";
        string player = LateFiles(GameReadFailures.NotedNames(playerFolder: true, startOnly: true), offerAgain: false);
        return files.Length == 0 ? player : player.Length == 0 ? files : files + "\n\n" + player;
    }

    public static string? DesktopOuterMessage(bool playing, Exception error)
        => !playing ? null : GameReadFailures.StartAny ? DesktopDamagedFiles() : DidNotStart(error);

    public static string LateFiles(IReadOnlyList<string> fileNames, bool offerAgain)
    {
        if (fileNames.Count == 0)
        {
            return "";
        }

        string kind = Kind(fileNames[0]);
        for (int i = 1; i < fileNames.Count && kind.Length > 0; i++)
        {
            if (Kind(fileNames[i]) != kind)
            {
                kind = "";
            }
        }

        string names = fileNames.Count == 1 ? Bare(fileNames[0]) : Listed(fileNames);
        string message = Sentence(names, kind: kind, one: fileNames.Count == 1);
        return offerAgain ? message + "\n\nThe next start offers to add the game files again." : message;
    }

    public static void WatchLateFiles(string gameFolder, bool offerAgain)
    {
        GameReadFailures.HandOver(names =>
        {
            if (names.Count == 0)
            {
                return;
            }

            bool gameFile = names.Any(static name => !GameReadFailures.IsPlayerFolder(name));
            if (offerAgain && gameFile)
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

            LegacyApplication.ShowMessage(LateFiles(names, offerAgain: offerAgain && gameFile));
        });
    }

    public static string? DamagedStart(string gameFolder)
    {
        if (!GameReadFailures.StartAny)
        {
            return null;
        }

        if (!GameReadFailures.StartHasGameFile)
        {
            return LateFiles(GameReadFailures.NotedNames(playerFolder: true, startOnly: true), offerAgain: false);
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

    private static string DidNotStart(Exception error)
    {
        string detail = error is GameFileErrorException fileError ? FileDetail(fileError) : error.Message;
        return "The game did not start.\n\n" + detail;
    }

    private static string FileDetail(GameFileErrorException error)
    {
        string sentence = error.Record.Report.Error?.PlayerSentence() ?? "The file was not read.";
        string bare = Bare(error.Record.Path);
        return sentence.Contains(bare, comparisonType: StringComparison.OrdinalIgnoreCase) ? sentence : sentence + " " + bare;
    }

    private static string Kind(string fileName)
        => GameReadFailures.IsPlayerFolder(fileName) ? "player"
        : Bare(fileName).EndsWith(".ilb", comparisonType: StringComparison.OrdinalIgnoreCase) ? "pictures"
        : Bare(fileName).EndsWith(".mld", comparisonType: StringComparison.OrdinalIgnoreCase) ? "texts" : "";

    private static string Sentence(string names, string kind, bool one)
        => kind switch
        {
            "pictures" => one ? $"The game file {names} is damaged. Its pictures are missing." : $"The game files {names} are damaged. Their pictures are missing.",
            "texts" => one ? $"The game file {names} is damaged. Its texts are missing." : $"The game files {names} are damaged. Their texts are missing.",
            "player" => one ? $"The file {names} in the player folder is damaged." : $"The files {names} in the player folder are damaged.",
            _ => one ? $"The game file {names} is damaged." : $"The game files {names} are damaged.",
        };

    private static string Bare(string fileName)
    {
        int slash = fileName.LastIndexOf('\\');
        int slashOther = fileName.LastIndexOf('/');
        int cut = Math.Max(slash, slashOther);
        return cut < 0 ? fileName : fileName[(cut + 1)..];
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
