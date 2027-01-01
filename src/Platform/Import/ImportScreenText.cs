using Aow.Game.Saves;
using Aow.Game.Text;
using Aow.Rtl;
using Aow.Rtl.Host;
using Aow.Rtl.Localize;

namespace Aow.Platform.Import;

/// <summary>The words of the screen that asks for the game files, the same on every phone. They are in the language of the device.</summary>
public static class ImportScreenText
{
    /// <summary>Call it first. A game that is started again has its settings and keeps their language.</summary>
    /// <param name="tag">The language of the device, such as <c>de-DE</c>.</param>
    public static void UseDeviceLanguage(string? tag) => LanguageFiles.UseDeviceLanguage(tag);

    public const string Incomplete = ImportText.Incomplete;

    public const string DamagedCopy = ImportText.DamagedCopy;

    private static string ExplanationLead
        => $"{PortMessage.Translate(ImportText.NeedsGameFiles)}\n\n•  {PortMessage.Translate(ImportText.WindowsInstaller)}\n•  {PortMessage.Translate(ImportText.ZipFile)}";

    public static string Choose => PortMessage.Translate(ImportText.Choose);

    public static string TitleFor(MobileStart mode) => PortMessage.Translate(mode == MobileStart.ImportAfterDamage ? ImportText.TitleAgain : ImportText.Title);

    public static string ExplanationFor(MobileStart mode, string? refusal = null)
    {
        // A message already says what is wrong. The unpack paragraph is the one that pushes Choose File off a phone.
        string body = mode is MobileStart.ImportAfterDamage or MobileStart.ImportIncomplete ? ExplanationLead : $"{ExplanationLead}\n\n{PortMessage.Translate(ImportText.FileCanGo)}";
        return mode == MobileStart.ImportAfterDamage
            ? PortMessage.Translate(ImportText.DamagedLead) + "\n\n" + body
            : mode == MobileStart.ImportIncomplete ? PortMessage.Translate(refusal ?? Incomplete) + "\n\n" + body : body;
    }

    public static string FailedStartMessage() => PortMessage.Translate(HostText.GameFilesNotRead) + "\n\n" + PortMessage.Translate(HostText.OpenAgain);

    /// <summary>A start that failed before any file was recorded. The phone still offers the files again.</summary>
    public static string FailedStartMessage(Exception error)
        => DidNotStart(error) + "\n\n" + PortMessage.Translate(HostText.FilesCanBeAddedAgain);

    /// <summary>The desktop sentence after the engine is up and a game file from this start did not read.</summary>
    public static string DamagedFiles()
        => PortMessage.Format(HostText.GameFilesDamaged, arguments: [string.Join(", ", values: GameReadFailures.NotedNames(playerFolder: false, startOnly: true).Select(PlayerFiles.ShownName))]);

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

    public static string Failure(Exception error) => error is GameImportException refusal ? refusal.PlayerMessage : $"{PortMessage.Translate(ImportText.Failed)}\n\n{FileErrorText.Reason(error)}";

    private static string DidNotStart(Exception error)
    {
        string detail = error is GameFileErrorException fileError ? FileDetail(fileError) : FileErrorText.Reason(error);
        return PortMessage.Translate(HostText.NotStarted) + "\n\n" + detail;
    }

    private static string FileDetail(GameFileErrorException error)
    {
        string sentence = FileErrorText.Sentence(error.Record.Report.Error);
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
