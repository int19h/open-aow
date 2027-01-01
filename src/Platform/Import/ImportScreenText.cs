using Aow.Game.Saves;
using Aow.Rtl;
using Aow.Rtl.Host;
using Aow.Rtl.Localize;

namespace Aow.Platform.Import;

/// <summary>The words of the screen that asks for the game files, the same on every phone.</summary>
public static class ImportScreenText
{
    public const string Title = "Add the game files";

    public const string TitleAgain = "Add the game files again";

    public const string DamagedLead = "The game files on this device are damaged or incomplete. Your saved games are kept.";

    public const string Incomplete = "The copy of the game is not complete.";

    public const string DamagedCopy = "This copy of the game is damaged. Download or copy it again.";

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

    public static string FailedStartMessage() => PortMessage.Translate(HostText.GameFilesNotRead) + "\n\n" + PortMessage.Translate(HostText.OpenAgain);

    /// <summary>A start that failed before any file was recorded. The phone still offers the files again.</summary>
    public static string FailedStartMessage(Exception error)
        => DidNotStart(error) + "\n\n" + PortMessage.Translate(HostText.FilesCanBeAddedAgain);

    /// <summary>The desktop sentence after the engine is up and a game file from this start did not read.</summary>
    public static string DamagedFiles()
        => RtlHost.PlayerSeesFiles
            ? PortMessage.Format(HostText.GameFilesDamaged, arguments: [GameReadFailures.StartText])
            : PortMessage.Translate(HostText.GameFilesDamagedClosed);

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
        return offerAgain ? message + "\n\n" + PortMessage.Translate(HostText.NextStartOffersFiles) : message;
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

    public static string Failure(Exception error)
    {
        string message = error is GameImportException ? error.Message : $"The import failed.\n\n{error.Message}";
        if (RtlHost.PlayerSeesFiles)
        {
            return message;
        }

        string shown = RtlHost.PlayerReason(message);
        return shown.Length == 0 ? PortMessage.Translate(HostText.ImportFailed) : shown;
    }

    private static string DidNotStart(Exception error)
    {
        string detail = error is GameFileErrorException fileError ? FileDetail(fileError) : error.Message;
        if (RtlHost.PlayerSeesFiles)
        {
            return PortMessage.Translate(HostText.NotStarted) + "\n\n" + detail;
        }

        string shown = RtlHost.PlayerReason(detail);
        return shown.Length == 0
            ? PortMessage.Translate(HostText.NotStarted)
            : PortMessage.Translate(HostText.NotStarted) + "\n\n" + shown;
    }

    private static string FileDetail(GameFileErrorException error)
    {
        string sentence = error.Record.Report.Error?.PlayerSentence() ?? PortMessage.Translate(HostText.FileNotRead);
        string bare = Bare(error.Record.Path);
        return sentence.Contains(bare, comparisonType: StringComparison.OrdinalIgnoreCase) ? sentence : sentence + " " + bare;
    }

    private static string Kind(string fileName)
        => GameReadFailures.IsPlayerFolder(fileName) ? "player"
        : Bare(fileName).EndsWith(".ilb", comparisonType: StringComparison.OrdinalIgnoreCase) ? "pictures"
        : Bare(fileName).EndsWith(".mld", comparisonType: StringComparison.OrdinalIgnoreCase) ? "texts" : "";

    private static string Sentence(string names, string kind, bool one)
        => PortMessage.Format((kind, one) switch
        {
            ("pictures", true) => HostText.PictureFileDamaged,
            ("pictures", false) => HostText.PictureFilesDamaged,
            ("texts", true) => HostText.TextFileDamaged,
            ("texts", false) => HostText.TextFilesDamaged,
            ("player", true) => HostText.PlayerFileDamaged,
            ("player", false) => HostText.PlayerFilesDamaged,
            (_, true) => HostText.OtherFileDamaged,
            (_, false) => HostText.OtherFilesDamaged,
        }, arguments: [names]);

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

        return PortMessage.Format(HostText.FileList, arguments: [string.Join(", ", values: bare[..^1]), bare[^1]]);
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
