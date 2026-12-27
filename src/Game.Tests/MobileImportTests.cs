using System.Diagnostics;
using System.IO.Compression;
using Aow.Formats;
using Aow.Formats.Original;
using Aow.Game.Draw.Images;
using Aow.Game.Saves;
using Aow.Platform;
using Aow.Platform.Import;
using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 722. The start uses the importer's rule, and a Release.hss the reader cannot read is refused.
/// On Windows the case check uses the WSL filesystem, because File.Exists there tells letter case
/// apart and Win32 ignores MatchCasing. This host refuses fsutil file setCaseSensitiveInfo with
/// access denied. On Linux a temporary directory tells letter case apart. On macOS the check mounts
/// a case-sensitive APFS image, because the default disk does not tell letter case apart.
/// </summary>
public sealed class MobileImportTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("aow-mobile-import-").FullName;
    private readonly List<(string Mount, string? Image)> _caseMounts = [];

    private string Game => Path.Combine(_root, "GameData");

    private string Saves => Path.Combine(_root, "user", "Save", "keep.asg");

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
        foreach ((string mount, string? image) in _caseMounts)
        {
            if (image is not null)
            {
                DetachImage(mount);
            }

            if (Directory.Exists(mount))
            {
                Directory.Delete(mount, recursive: true);
            }

            if (image is null)
            {
                continue;
            }

            if (Directory.Exists(image))
            {
                Directory.Delete(image, recursive: true);
            }
            else if (File.Exists(image))
            {
                File.Delete(image);
            }
        }
    }

    [Fact]
    public void AHandBuiltReleaseFileReads()
    {
        FileProfile profile = FileProfile.Find("scenario-set") ?? throw new InvalidOperationException("The scenario-set profile is missing.");
        _ = GameFiles.Import(ReleaseFile(), profile, kind: "scenario-set", fileName: "Release.hss");
    }

    [Fact]
    public void AnUnreadableReleaseFileIsRefused()
    {
        PutSave();
        using MemoryStream zip = Zip(("Release/Release.hss", "release"u8.ToArray()), ("Scenario/Custom/A.hsm", "map"u8.ToArray()));
        _ = Assert.Throws<GameImportException>(() => GameDataImporter.Import(zip, folder: Game));
        Assert.Equal("kept", File.ReadAllText(Saves));
        Assert.False(Directory.Exists(Game));

        using MemoryStream damaged = Zip(RequiredEntries("release"u8.ToArray()));
        GameImportException refused = Assert.Throws<GameImportException>(() => GameDataImporter.Import(damaged, folder: Game));
        Assert.Equal(ImportScreenText.DamagedCopy, refused.Message);
        Assert.Equal("kept", File.ReadAllText(Saves));
        Assert.False(Directory.Exists(Game));
    }

    [Fact]
    public void AStartRefusesAReleaseFileTheReaderCannotRead()
    {
        PutNames(body: "release"u8.ToArray());
        Assert.False(GameDataImporter.FindGame(Game));
    }

    [Fact]
    public void AFailedStartOffersImportAgainAndAGoodCopyReplacesOnlyTheGame()
    {
        PutNames(body: ReleaseFile());
        PutSave();
        GameDataImporter.OfferAgain(Game);
        Assert.False(GameDataImporter.FindGame(Game));
        Assert.Equal("kept", File.ReadAllText(Saves));

        using MemoryStream zip = Zip(RequiredEntries(ReleaseFile()));
        GameDataImporter.Import(zip, folder: Game);
        Assert.False(File.Exists(Game + ".reimport"));
        Assert.True(GameDataImporter.FindGame(Game));
        Assert.Equal("kept", File.ReadAllText(Saves));
    }

    [Fact]
    public void ACancelledSecondImportLeavesTheSavesAndTheOffer()
    {
        PutNames(body: ReleaseFile());
        PutSave();
        GameDataImporter.OfferAgain(Game);
        Assert.False(GameDataImporter.FindGame(Game));
        Assert.True(File.Exists(Game + ".reimport"));
        Assert.Equal("kept", File.ReadAllText(Saves));
        Assert.True(File.Exists(Path.Combine(Game, "Release", "Release.hss")));
    }

    [Fact]
    public void APlayerFileIsNotAFailureOfTheGameData()
    {
        PutSave();
        string player = Path.Combine(_root, "user");
        Assert.False(GameDataImporter.IsGameDataFailure(FileError(Saves, layer: "user"), playerFolder: player));
        Assert.False(GameDataImporter.IsGameDataFailure(new InvalidOperationException("outer", innerException: FileError(Saves, layer: "user")), playerFolder: player));
        Assert.False(GameDataImporter.IsGameDataFailure(new ConversionException(new FormatDiagnostic(Codes.Corrupt, Message: "refused") { File = Saves }), playerFolder: player));
        Assert.False(GameDataImporter.IsGameDataFailure(FileError(Saves, layer: "root"), playerFolder: player));
        Assert.False(GameDataImporter.IsGameDataFailure(new ConversionException(new FormatDiagnostic(Codes.Corrupt, Message: "refused") { File = @"EmailIn\egames.pfs" }), playerFolder: player));
        Assert.False(GameDataImporter.IsGameDataFailure(new ConversionException(new FormatDiagnostic(Codes.Corrupt, Message: "refused") { File = @"game\User\list.ahl" }), playerFolder: player));
    }

    [Fact]
    public void AFailureWithNoFileAsksForTheGameAgain()
    {
        string player = Path.Combine(_root, "user");
        IOException disk = new("The disk is full.");
        Assert.True(GameDataImporter.IsGameDataFailure(new ConversionException(new FormatDiagnostic(Codes.Corrupt, Message: "refused")), playerFolder: player));
        Assert.True(GameDataImporter.IsGameDataFailure(disk, playerFolder: player));
        Assert.True(GameDataImporter.IsGameDataFailure(new InvalidDataException("Invalid MLD header"), playerFolder: player));
        Assert.False(GameDataImporter.IsGameDataFailure(new OutOfMemoryException(), playerFolder: player));
        string text = ImportScreenText.FailedStartMessage(disk);
        Assert.Contains("The game did not start.", text, comparisonType: StringComparison.Ordinal);
        Assert.Contains("The disk is full.", text, comparisonType: StringComparison.Ordinal);
        Assert.Contains("The game files can be added again at the next start if they are the cause.", text, comparisonType: StringComparison.Ordinal);
        Assert.DoesNotContain("cannot be read", text, comparisonType: StringComparison.Ordinal);
        Assert.Equal(MobileStart.ImportDamaged, GameDataImporter.Next(Game, playerFolder: player, failure: disk));
        Assert.True(File.Exists(Game + ".reimport"));
    }

    [Fact]
    public void ANamedGameFileAndARecordedFileBlameTheGameFiles()
    {
        string release = Path.Combine(Game, "Release", "Release.hss");
        GameReadFailures.Clear();
        try
        {
            string named = ImportScreenText.FailedStartMessage(FileError(release, layer: "root"));
            Assert.Equal("The game did not start.\n\nrefused Release.hss\n\nThe game files can be added again at the next start if they are the cause.", named);
            Assert.DoesNotContain(Game, named, comparisonType: StringComparison.OrdinalIgnoreCase);
            GameReadFailures.Note(@"Release\Ability.pfs", reason: "cut");
            Assert.Contains("The disk is full.", ImportScreenText.FailedStartMessage(new IOException("The disk is full.")), comparisonType: StringComparison.Ordinal);
            Assert.DoesNotContain("cannot be read", ImportScreenText.FailedStartMessage(new IOException("The disk is full.")), comparisonType: StringComparison.Ordinal);
            Assert.Contains("Ability.pfs", ImportScreenText.DamagedFiles(), comparisonType: StringComparison.OrdinalIgnoreCase);
            string? desktop = ImportScreenText.DesktopDamagedFiles();
            Assert.NotNull(desktop);
            Assert.Contains("Ability.pfs", desktop, comparisonType: StringComparison.OrdinalIgnoreCase);
            Assert.Equal(ImportScreenText.FailedStartMessage(), ImportScreenText.DamagedStart(Game));
            Assert.True(File.Exists(Game + ".reimport"));
        }
        finally
        {
            GameReadFailures.Clear();
            Assert.Null(ImportScreenText.DesktopDamagedFiles());
        }
    }

    [Fact]
    public async Task TheHostListIsSharedWithAForkedFlow()
    {
        GameReadFailures.Open();
        GameReadFailures.Clear();
        try
        {
            await Task.Run(() => GameReadFailures.Note(@"Images\TargHex.ILB", reason: "cut"));
            Assert.Contains("TargHex", GameReadFailures.Text, comparisonType: StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            GameReadFailures.Clear();
        }
    }

    [Fact]
    public void AKnownFileTakesTheGenerationOfThePresentLoad()
    {
        GameReadFailures.Open();
        GameReadFailures.Clear();
        List<string> shown = [];
        try
        {
            GameReadFailures.BeginLoad();
            GameReadFailures.Note(@"Images\A.ILB", reason: "cut");
            Assert.Contains("A.ILB", GameReadFailures.LoadBlameText, comparisonType: StringComparison.OrdinalIgnoreCase);
            GameReadFailures.BeginLoad();
            Assert.DoesNotContain("A.ILB", GameReadFailures.LoadBlameText, comparisonType: StringComparison.OrdinalIgnoreCase);
            GameReadFailures.Note(@"Images\a.ilb", reason: "cut");
            Assert.Contains("A.ILB", GameReadFailures.LoadBlameText, comparisonType: StringComparison.OrdinalIgnoreCase);
            GameReadFailures.HandOver(shown.AddRange);
            GameReadFailures.ShowPending();
            Assert.Empty(shown);
            GameReadFailures.BeginLoad();
            GameReadFailures.Note(@"Images\B.ILB", reason: "cut");
            GameReadFailures.ShowPending();
            Assert.Equal(@"Images\B.ILB", Assert.Single(shown));
            GameReadFailures.BeginLoad();
            GameReadFailures.Note(@"Images\B.ILB", reason: "cut");
            Assert.Contains("B.ILB", GameReadFailures.LoadBlameText, comparisonType: StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("A.ILB", GameReadFailures.LoadBlameText, comparisonType: StringComparison.OrdinalIgnoreCase);
            GameReadFailures.ShowPending();
            _ = Assert.Single(shown);
        }
        finally
        {
            GameReadFailures.Clear();
        }
    }

    [Fact]
    public void AGameFolderWithUserAndSaveInItsPathStillRecordsItsFiles()
    {
        string folder = Path.Combine(_root, "User", "Save", "Age of Wonders");
        string library = Path.Combine(folder, "Images", "TargHex.ILB");
        GameReadFailures.Open();
        GameReadFailures.Clear();
        GameReadFailures.UseGameFolder(folder);
        try
        {
            Assert.False(GameReadFailures.IsPlayerFile(library));
            Assert.False(GameReadFailures.IsPlayerFile(library.ToUpperInvariant()));
            Assert.False(GameReadFailures.IsPlayerFile(library.Replace('\\', '/')));
            Assert.True(GameReadFailures.IsPlayerFile(Path.Combine(folder, "Save", "wide.asg")));
            Assert.True(GameReadFailures.IsPlayerFile(Path.Combine(folder, "User", "narrow.oail")));
            Assert.True(GameReadFailures.IsPlayerFile(Path.Combine(folder, "EmailIn", "turn.asg")));
            Assert.True(GameReadFailures.IsPlayerFile(Path.Combine(folder, "EmailOut", "turn.asg")));
            Assert.False(GameReadFailures.IsPlayerFile(@"Images\TargHex.ILB"));
            Assert.True(GameReadFailures.IsPlayerFile(@"User\narrow.oail"));
            GameReadFailures.NoteGameFile(library, reason: "cut");
            Assert.Contains("TargHex.ILB", GameReadFailures.Text, comparisonType: StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            GameReadFailures.Clear();
            GameReadFailures.UseGameFolder("");
        }
    }

    [Fact]
    public void ALaterAimOfADamagedTargetLibraryQueuesNoDrawMessage()
    {
        using IDisposable faults = DrawFault.IsolateForTests();
        WarningLogger logs = new();
        using IDisposable logScope = logs.Isolate();
        DrawFault.Reporting = true;
        List<string> shown = [];
        DrawFault.ShowMessage = shown.Add;
        GameReadFailures.Open();
        GameReadFailures.Clear();
        CustomImageLibrary library = new(owner: null);
        try
        {
            string held = Path.Combine(_root, "Images", "TargHex.ILB");
            library.FileName = "";
            library.ReadFailed = true;
            GameReadFailures.HandOver(names => shown.Add(ImportScreenText.LateFiles(names, offerAgain: false)));
            GameReadFailures.Note(held, reason: "cut");
            RecordMiss(library, itemKind: "Target");
            RecordPlainDraw();
            MainForm.ShowPendingMessages();
            Assert.Equal(2, shown.Count);
            Assert.Contains("TargHex.ILB", shown[0], comparisonType: StringComparison.OrdinalIgnoreCase);
            Assert.Contains("pictures", shown[0], comparisonType: StringComparison.Ordinal);
            Assert.DoesNotContain("while drawing", shown[0], comparisonType: StringComparison.Ordinal);
            Assert.Contains("while drawing", shown[1], comparisonType: StringComparison.Ordinal);
            Assert.Contains(logs.Errors, error => error is MissingPictureException);

            shown.Clear();
            logs.Errors.Clear();
            DrawFault.ResetForGame();
            GameReadFailures.BeginLoad();
            GameReadFailures.Note(held, reason: "cut");
            RecordMiss(library, itemKind: "Target");
            MainForm.ShowPendingMessages();
            Assert.Empty(shown);
            MissingPictureException miss = Assert.IsType<MissingPictureException>(Assert.Single(logs.Errors, error => error is MissingPictureException));
            Assert.True(miss.Noted);
            Assert.DoesNotContain("TargHex", miss.Message, comparisonType: StringComparison.OrdinalIgnoreCase);
            Assert.Contains("no image at index", miss.Message, comparisonType: StringComparison.Ordinal);
        }
        finally
        {
            library.Dispose();
            DrawFault.ShowMessage = null;
            DrawFault.Reporting = false;
            GameReadFailures.Clear();
        }
    }

    [Fact]
    public void FilesWaitingInOneFrameShareOneMessage()
    {
        GameReadFailures.Open();
        GameReadFailures.Clear();
        Action<string> savedMessage = LegacyApplication.MessageHandler;
        List<string> shown = [];
        string folder = Path.Combine(_root, "game");
        try
        {
            Assert.Equal(
                "The game file TargHex.ILB is damaged. Its pictures are missing.",
                ImportScreenText.LateFiles([@"Images\TargHex.ILB"], offerAgain: false));
            Assert.Equal(
                "The game files ELVWR.ILB, NYMPH.ILB and ELVHE.ILB are damaged. Their pictures are missing.",
                ImportScreenText.LateFiles(
                    [@"Images\UNITS\Elv\ELVWR.ILB", @"Images\UNITS\Elv\NYMPH.ILB", @"Images\UNITS\Elv\ELVHE.ILB"],
                    offerAgain: false));
            Assert.Equal(
                "The game files ELVWR.ILB and ResStr.mld are damaged.",
                ImportScreenText.LateFiles([@"Images\UNITS\Elv\ELVWR.ILB", @"Dict\ResStr.mld"], offerAgain: false));
            Assert.Equal(
                "The game files ResStr.mld and Brief.mld are damaged. Their texts are missing.",
                ImportScreenText.LateFiles([@"Dict\ResStr.mld", @"Dict\Brief.mld"], offerAgain: false));

            LegacyApplication.MessageHandler = shown.Add;
            ImportScreenText.WatchLateFiles(folder, offerAgain: true);
            GameReadFailures.Note(@"Images\UNITS\Elv\ELVWR.ILB", reason: "cut");
            GameReadFailures.Note(@"Images\UNITS\Elv\NYMPH.ILB", reason: "cut");
            GameReadFailures.Note(@"Images\UNITS\Elv\ELVHE.ILB", reason: "cut");
            GameReadFailures.ShowPending();
            string message = Assert.Single(shown);
            Assert.Equal(
                "The game files ELVWR.ILB, NYMPH.ILB and ELVHE.ILB are damaged. Their pictures are missing.\n\nThe next start offers to add the game files again.",
                message);
            Assert.True(File.Exists(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + ".reimport"));
            GameReadFailures.ShowPending();
            _ = Assert.Single(shown);

            shown.Clear();
            GameReadFailures.Note(@"Dict\ResStr.mld", reason: "cut");
            GameReadFailures.Note(@"Images\UNITS\Elv\ELVSW.ILB", reason: "cut");
            GameReadFailures.ShowPending();
            Assert.Equal(
                "The game files ResStr.mld and ELVSW.ILB are damaged.\n\nThe next start offers to add the game files again.",
                Assert.Single(shown));
            Assert.DoesNotContain("pictures", shown[0], comparisonType: StringComparison.Ordinal);
            Assert.DoesNotContain("texts", shown[0], comparisonType: StringComparison.Ordinal);

            shown.Clear();
            GameReadFailures.NoteGameFile(@"User\face.oail", reason: "cut");
            GameReadFailures.Note(@"Images\GENERAL.ILB", reason: "cut");
            GameReadFailures.ShowPending();
            Assert.Equal(
                "The game file GENERAL.ILB is damaged. Its pictures are missing.\n\nThe next start offers to add the game files again.",
                Assert.Single(shown));
            Assert.DoesNotContain("face.oail", shown[0], comparisonType: StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            LegacyApplication.MessageHandler = savedMessage;
            GameReadFailures.Clear();
        }
    }

    [Fact]
    public void ADamagedCombatLibraryLogsTheMissAndQueuesNoDrawMessage()
    {
        using IDisposable faults = DrawFault.IsolateForTests();
        WarningLogger logs = new();
        using IDisposable logScope = logs.Isolate();
        DrawFault.Reporting = true;
        List<string> shown = [];
        DrawFault.ShowMessage = shown.Add;
        GameReadFailures.Open();
        GameReadFailures.Clear();
        string savedBase = ImageLibraries.BaseImageLibraryPath;
        ImageLibraries.BaseImageLibraryPath = "";
        string full = Path.GetFullPath(Path.Combine(_root, "COMBAT.ILB"));
        // Three bytes, the start of an ILB header, so the load ends on the short read.
        File.WriteAllBytes(full, bytes: [3, 0x49, 0x4C]);
        CustomImageLibrary combat = new(owner: null);
        CustomImageLibrary general = new(owner: null);
        try
        {
            _ = Assert.ThrowsAny<Exception>(() => combat.LoadFromFile(full));
            combat.ReadFailed = true;
            Assert.False(string.IsNullOrEmpty(combat.FileName));
            Assert.EndsWith("COMBAT.ILB", combat.FileName, comparisonType: StringComparison.OrdinalIgnoreCase);
            GameReadFailures.Note(full, reason: "cut");
            RecordMiss(combat, itemKind: "TacticalBattleUnitHexSprite");
            DrawFault.ShowPending();
            Assert.Empty(shown);
            MissingPictureException combatMiss = Assert.IsType<MissingPictureException>(Assert.Single(logs.Errors, error => error is MissingPictureException));
            Assert.True(combatMiss.Noted);
            Assert.Contains("COMBAT.ILB", combatMiss.Message, comparisonType: StringComparison.OrdinalIgnoreCase);

            general.FileName = Path.Combine("Images", "GENERAL.ILB");
            Assert.False(general.ReadFailed);
            RecordMiss(general, itemKind: "General");
            DrawFault.ShowPending();
            string message = Assert.Single(shown);
            Assert.Contains("while drawing", message, comparisonType: StringComparison.Ordinal);
        }
        finally
        {
            combat.Dispose();
            general.Dispose();
            ImageLibraries.BaseImageLibraryPath = savedBase;
            DrawFault.ShowMessage = null;
            DrawFault.Reporting = false;
            GameReadFailures.Clear();
        }
    }

    private static void RecordNull(string itemKind)
    {
        try
        {
            _ = ImageDraw.Required(library: null, index: 1);
        }
        catch (Exception error)
        {
            Assert.True(DrawFault.Record(error, itemKind: itemKind));
        }
    }

    private static void RecordMiss(CustomImageLibrary library, string itemKind)
    {
        try
        {
            _ = ImageDraw.Required(library, index: 1);
        }
        catch (Exception error)
        {
            Assert.True(DrawFault.Record(error, itemKind: itemKind));
        }
    }

    private static void RecordPlainDraw()
    {
        try
        {
            throw new InvalidOperationException("cursor");
        }
        catch (Exception error)
        {
            Assert.True(DrawFault.Record(error, itemKind: "Cursor"));
        }
    }

    [Fact]
    public void ASilentToolAndAPlayingStartAreTheOuterChoice()
    {
        GameReadFailures.Open();
        GameReadFailures.Clear();
        try
        {
            IOException disk = new("The disk is full.");
            Assert.Null(ImportScreenText.DesktopOuterMessage(playing: false, error: disk));
            GameReadFailures.Note(@"Dict\ResStr.mld", reason: "cut");
            Assert.Null(ImportScreenText.DesktopOuterMessage(playing: false, error: disk));
            string text = ImportScreenText.DesktopOuterMessage(playing: true, error: disk) ?? throw new InvalidOperationException("The start has no text.");
            Assert.Contains("ResStr.mld", text, comparisonType: StringComparison.OrdinalIgnoreCase);
            Assert.Contains("damaged or incomplete", text, comparisonType: StringComparison.Ordinal);
            Assert.DoesNotContain("The disk is full.", text, comparisonType: StringComparison.Ordinal);
            GameReadFailures.Clear();
            GameReadFailures.HandOver(_ => { });
            GameReadFailures.Note(@"Images\TargHex.ILB", reason: "cut");
            string late = ImportScreenText.DesktopOuterMessage(playing: true, error: disk) ?? throw new InvalidOperationException("The start has no text.");
            Assert.Contains("The game did not start.", late, comparisonType: StringComparison.Ordinal);
            Assert.Contains("The disk is full.", late, comparisonType: StringComparison.Ordinal);
            Assert.DoesNotContain("TargHex", late, comparisonType: StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            GameReadFailures.Clear();
        }
    }

    [Fact]
    public void AChecksumNamesTheFileAndAnyOtherErrorGivesItsMessage()
    {
        string release = Path.Combine(_root, path2: "sets", path3: "Release.hss");
        GameFileErrorException checksum = new(new FileLogRecord(
            release,
            layer: "root",
            report: new GameFileReport
            {
                Operation = "open",
                Profile = GameProfile.WorldMap,
                Error = new FormatDiagnostic(Codes.Checksum, Message: "The scenario set checksum does not match its contents.") { Value = "ab" },
            }));
        Assert.Null(ImportScreenText.DesktopOuterMessage(playing: false, error: checksum));
        Assert.Equal(
            "The game did not start.\n\nThe scenario set checksum does not match its contents. Value: ab. Release.hss",
            ImportScreenText.DesktopOuterMessage(playing: true, error: checksum));
        string phone = ImportScreenText.FailedStartMessage(checksum);
        Assert.StartsWith("The game did not start.\n\nThe scenario set checksum does not match its contents. Value: ab. Release.hss", phone, comparisonType: StringComparison.Ordinal);
        Assert.Contains("The game files can be added again at the next start if they are the cause.", phone, comparisonType: StringComparison.Ordinal);
        Assert.DoesNotContain(Path.GetDirectoryName(release)!, phone, comparisonType: StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AMissingResStrIsNamedAndAnotherDictionaryIsNot()
    {
        string root = Path.Combine(_root, "dicts");
        GameReadFailures.Clear();
        GameReadFailures.UseGameFolder(root);
        try
        {
            MldDictionary dictionary = new();
            dictionary.Open(Path.Combine(root, "Dict", "RESSTR.MLD"));
            Assert.Contains("RESSTR.MLD", GameReadFailures.StartText, comparisonType: StringComparison.OrdinalIgnoreCase);
            dictionary.Open(Path.Combine(root, "Dict", "Brief.mld"));
            Assert.DoesNotContain("Brief.mld", GameReadFailures.Text, comparisonType: StringComparison.OrdinalIgnoreCase);
            string text = ImportScreenText.DesktopDamagedFiles() ?? throw new InvalidOperationException("The start has no text.");
            Assert.Contains("RESSTR.MLD", text, comparisonType: StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            GameReadFailures.Clear();
            GameReadFailures.UseGameFolder("");
        }
    }

    [Fact]
    public void AFileInThePlayerFolderIsNamedAndWritesNoMark()
    {
        string game = Path.Combine(_root, "install");
        string player = Path.Combine(_root, "documents");
        _ = Directory.CreateDirectory(Path.Combine(game, "Images"));
        _ = Directory.CreateDirectory(Path.Combine(player, "Images"));
        File.WriteAllBytes(Path.Combine(game, "Images", "General.ilb"), bytes: [1, 2, 3, 4]);
        File.WriteAllBytes(Path.Combine(player, "Images", "General.ilb"), bytes: [3]);
        IFileSystem saved = RtlHost.Files;
        Action<string> savedMessage = LegacyApplication.MessageHandler;
        List<string> shown = [];
        GameReadFailures.Clear();
        GameReadFailures.UseGameFolder(game);
        try
        {
            RtlHost.Files = new LayeredFileSystem(game, userDirectory: player);
            string library = Path.Combine(game, "Images", "General.ilb");
            GameReadFailures.NoteGameFile(library, reason: "cut");
            Assert.Equal("The file General.ilb in the player folder is damaged.", ImportScreenText.DamagedStart(game));
            Assert.False(File.Exists(game + ".reimport"));
            GameReadFailures.Clear();
            LegacyApplication.MessageHandler = shown.Add;
            ImportScreenText.WatchLateFiles(game, offerAgain: true);
            GameReadFailures.NoteGameFile(library, reason: "cut");
            GameReadFailures.ShowPending();
            Assert.Equal("The file General.ilb in the player folder is damaged.", Assert.Single(shown));
            Assert.False(File.Exists(Path.TrimEndingDirectorySeparator(Path.GetFullPath(game)) + ".reimport"));
            GameReadFailures.Clear();
            GameReadFailures.Note(@"Images\A.ILB", reason: "cut", playerFolder: true);
            GameReadFailures.Note(@"Images\B.ILB", reason: "cut", playerFolder: true);
            Assert.Equal(
                "The files A.ILB and B.ILB in the player folder are damaged.",
                ImportScreenText.LateFiles([@"Images\A.ILB", @"Images\B.ILB"], offerAgain: false));
        }
        finally
        {
            LegacyApplication.MessageHandler = savedMessage;
            RtlHost.Files = saved;
            GameReadFailures.Clear();
            GameReadFailures.UseGameFolder("");
        }
    }

    [Fact]
    public void AMissingLibraryDrawQueuesNoSecondMessage()
    {
        using IDisposable faults = DrawFault.IsolateForTests();
        WarningLogger logs = new();
        using IDisposable logScope = logs.Isolate();
        DrawFault.Reporting = true;
        List<string> shown = [];
        DrawFault.ShowMessage = shown.Add;
        GameReadFailures.Open();
        GameReadFailures.Clear();
        try
        {
            GameReadFailures.HandOver(names => shown.Add(ImportScreenText.LateFiles(names, offerAgain: false)));
            GameReadFailures.Note(@"Images\TargHex.ILB", reason: "The file is missing.");
            RecordNull(itemKind: "Target");
            MainForm.ShowPendingMessages();
            string message = Assert.Single(shown);
            Assert.Contains("TargHex.ILB", message, comparisonType: StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("while drawing", message, comparisonType: StringComparison.Ordinal);
            MissingPictureException miss = Assert.IsType<MissingPictureException>(Assert.Single(logs.Errors, error => error is MissingPictureException));
            Assert.True(miss.Noted);
        }
        finally
        {
            DrawFault.ShowMessage = null;
            DrawFault.Reporting = false;
            GameReadFailures.Clear();
        }
    }

    [Fact]
    public void ANotedMissAndAPlainMissOfOneKindStayApart()
    {
        using IDisposable faults = DrawFault.IsolateForTests();
        WarningLogger logs = new();
        using IDisposable logScope = logs.Isolate();
        DrawFault.Reporting = true;
        List<string> shown = [];
        DrawFault.ShowMessage = shown.Add;
        CustomImageLibrary noted = new(owner: null) { ReadFailed = true, FileName = "" };
        CustomImageLibrary plain = new(owner: null) { FileName = "GENERAL.ILB" };
        try
        {
            RecordMiss(noted, itemKind: "Target");
            RecordMiss(plain, itemKind: "Target");
            DrawFault.ShowPending();
            Assert.Contains("while drawing", Assert.Single(shown), comparisonType: StringComparison.Ordinal);
            MissingPictureException[] misses = [.. logs.Errors.OfType<MissingPictureException>()];
            Assert.Equal(2, misses.Length);
            Assert.True(misses[0].Noted);
            Assert.False(misses[1].Noted);
        }
        finally
        {
            noted.Dispose();
            plain.Dispose();
            DrawFault.ShowMessage = null;
            DrawFault.Reporting = false;
        }
    }

    [Fact]
    public void AMessageLeavesOutTheUnpackParagraph()
    {
        Assert.Contains("unpacks the file", ImportScreenText.ExplanationFor(MobileStart.Import), comparisonType: StringComparison.Ordinal);
        Assert.DoesNotContain("unpacks the file", ImportScreenText.ExplanationFor(MobileStart.ImportAfterDamage), comparisonType: StringComparison.Ordinal);
        Assert.DoesNotContain("unpacks the file", ImportScreenText.ExplanationFor(MobileStart.ImportIncomplete), comparisonType: StringComparison.Ordinal);
        Assert.Contains("Choose one of these", ImportScreenText.ExplanationFor(MobileStart.ImportAfterDamage), comparisonType: StringComparison.Ordinal);
        Assert.Contains("Choose one of these", ImportScreenText.ExplanationFor(MobileStart.ImportIncomplete), comparisonType: StringComparison.Ordinal);
    }

    [Fact]
    public void AMissingFolderLogsThatThereAreNoGameFilesYet()
    {
        WarningLogger logs = new();
        using IDisposable scope = logs.Isolate();
        Assert.False(GameDataImporter.CanStart(Path.Combine(_root, "absent")));
        Assert.Null(GameDataImporter.LastRefusal);
        Assert.Contains(logs.Texts, text => text.Contains("No game files yet", comparisonType: StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Texts, text => text.Contains("Missing:", comparisonType: StringComparison.Ordinal));
        logs.Texts.Clear();
        _ = Directory.CreateDirectory(Game);
        Assert.False(GameDataImporter.CanStart(Game));
        Assert.Equal(ImportScreenText.Incomplete, GameDataImporter.LastRefusal);
        Assert.Contains(logs.Texts, text => text.Contains("Missing:", comparisonType: StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Texts, text => text.Contains("No game files yet", comparisonType: StringComparison.Ordinal));
    }

    [Fact]
    public void AGameFileAndAnAmbiguousInstallAreFailuresOfTheGameData()
    {
        string player = Path.Combine(_root, "user");
        string release = Path.Combine(Game, "Release", "Release.hss");
        Assert.True(GameDataImporter.IsGameDataFailure(FileError(release, layer: "root"), playerFolder: player));
        Assert.True(GameDataImporter.IsGameDataFailure(new ConversionException(new FormatDiagnostic(Codes.Corrupt, Message: "refused") { File = release }), playerFolder: player));
        Assert.True(GameDataImporter.IsGameDataFailure(new IOException("Ambiguous install name: Release"), playerFolder: player));
        Assert.True(GameDataImporter.IsGameDataFailure(new ConversionException(new FormatDiagnostic(Codes.Corrupt, Message: "refused") { File = @"RELEASE\Heroes.PFS" }), playerFolder: player));
        Assert.True(GameDataImporter.IsGameDataFailure(new ConversionException(new FormatDiagnostic(Codes.Corrupt, Message: "refused") { File = @"Users\list.ahl" }), playerFolder: player));
        Assert.True(GameDataImporter.IsGameDataFailure(new ConversionException(new FormatDiagnostic(Codes.Corrupt, Message: "refused") { File = @"Game\User.txt" }), playerFolder: player));
    }

    [Fact]
    public void ThePhoneAsksOnceAndASecondStartPlays()
    {
        PutNames(body: ReleaseFile());
        string player = Path.Combine(_root, "user");
        Assert.Equal(MobileStart.Play, GameDataImporter.Next(Game, playerFolder: player));
        GameDataImporter.OfferAgain(Game);
        Assert.Equal(MobileStart.ImportAfterDamage, GameDataImporter.Next(Game, playerFolder: player));
        Assert.False(File.Exists(Game + ".reimport"));
        Assert.Equal(MobileStart.Play, GameDataImporter.Next(Game, playerFolder: player));
    }

    [Fact]
    public void APlayerFileStopsAndAGameFileAsksAgain()
    {
        string player = Path.Combine(_root, "user");
        Assert.Equal(MobileStart.Play, GameDataImporter.Next(Game, playerFolder: player, failure: new OutOfMemoryException()));
        Assert.False(File.Exists(Game + ".reimport"));
        Assert.Equal(MobileStart.Play, GameDataImporter.Next(Game, playerFolder: player, failure: FileError(Saves, layer: "user")));
        Assert.False(File.Exists(Game + ".reimport"));
        Assert.Equal(MobileStart.ImportDamaged, GameDataImporter.Next(Game, playerFolder: player, failure: new IOException("The disk is full.")));
        Assert.True(File.Exists(Game + ".reimport"));
        File.Delete(Game + ".reimport");
        string release = Path.Combine(Game, "Release", "Release.hss");
        Assert.Equal(MobileStart.ImportDamaged, GameDataImporter.Next(Game, playerFolder: player, failure: FileError(release, layer: "root")));
        Assert.True(File.Exists(Game + ".reimport"));
    }

    [Fact]
    public void AnEmptyFolderAsksAndAPartialCopySaysIncomplete()
    {
        string player = Path.Combine(_root, "user");
        Assert.Equal(MobileStart.Import, GameDataImporter.Next(Path.Combine(_root, "absent"), playerFolder: player));
        _ = Directory.CreateDirectory(Game);
        Assert.Equal(MobileStart.ImportIncomplete, GameDataImporter.Next(Game, playerFolder: player));
    }

    [Fact]
    public void TheImportOfferIsOneStart()
    {
        PutNames(body: ReleaseFile());
        PutSave();
        GameDataImporter.OfferAgain(Game);
        Assert.True(GameDataImporter.TakeImportOffer(Game));
        Assert.False(File.Exists(Game + ".reimport"));
        Assert.True(GameDataImporter.FindGame(Game));
        Assert.Equal("kept", File.ReadAllText(Saves));
    }

    [Fact]
    public void AMixedCaseGameIsPresentForTheStart()
    {
        string folder = CaseSensitiveDirectory();
        _ = Directory.CreateDirectory(Path.Combine(folder, "RELEASE"));
        File.WriteAllBytes(Path.Combine(folder, "RELEASE", "release.HSS"), bytes: ReleaseFile());
        _ = Directory.CreateDirectory(Path.Combine(folder, "Scenario", "Custom"));
        WriteRequiredExceptRelease(folder, release: ReleaseFile());
        Assert.False(File.Exists(Path.Combine(folder, "Release", "Release.hss")), userMessage: "The exact spelling exists, so this directory does not tell letter case apart.");
        string? shipped = ConfiguredPaths.MissingShippedContent(folder);
        if (OperatingSystem.IsWindows())
        {
            // Win32 matches names itself and ignores EnumerationOptions.MatchCasing.
            Assert.False(GameDataImporter.FindGame(folder));
            Assert.NotNull(shipped);
        }
        else
        {
            Assert.True(GameDataImporter.FindGame(folder));
            Assert.NotNull(shipped);
        }
    }

    private static GameFileErrorException FileError(string path, string layer)
        => new(new FileLogRecord(path, layer: layer, report: new GameFileReport
        {
            Operation = "open",
            Profile = GameProfile.WorldMap,
            Error = new FormatDiagnostic(Codes.Corrupt, Message: "refused") { File = path },
        }));

    private void PutSave()
    {
        _ = Directory.CreateDirectory(Path.GetDirectoryName(Saves)!);
        File.WriteAllText(Saves, contents: "kept");
    }

    private void PutNames(byte[] body)
    {
        foreach ((string name, byte[] content) in RequiredEntries(body))
        {
            string path = Path.Combine(Game, name.Replace('/', Path.DirectorySeparatorChar));
            _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes: content);
        }
    }

    // The other required names, in their own spelling. Release.hss stays the mixed-case file already written.
    private static void WriteRequiredExceptRelease(string folder, byte[] release)
    {
        foreach ((string name, byte[] content) in RequiredEntries(release))
        {
            if (name.Equals("Release/Release.hss", comparisonType: StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string relative = name.StartsWith("Release/", comparisonType: StringComparison.OrdinalIgnoreCase)
                ? Path.Combine("RELEASE", name["Release/".Length..].Replace('/', Path.DirectorySeparatorChar))
                : name.Replace('/', Path.DirectorySeparatorChar);
            string path = Path.Combine(folder, relative);
            _ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes: content);
        }
    }

    // Release.hss is the given body. Every other name is one byte. The campaign maps are here because
    // a successful import refuses a copy that lacks one of them.
    internal static (string Name, byte[] Body)[] RequiredEntries(byte[] release)
    {
        byte[] one = [1];
        return
        [
            .. GameContent.Required.Select(relative => (
                Name: relative,
                Body: relative.Equals("Release/Release.hss", comparisonType: StringComparison.OrdinalIgnoreCase) ? release : one)),
            .. GameContent.CampaignMaps.Select(relative => (Name: relative, Body: one)),
        ];
    }

    private string CaseSensitiveDirectory()
    {
        if (OperatingSystem.IsWindows())
        {
            return WindowsCaseDirectory();
        }

        if (OperatingSystem.IsMacOS())
        {
            return MacCaseDirectory();
        }

        string created = Directory.CreateTempSubdirectory("aow-case-").FullName;
        _caseMounts.Add((created, null));
        ProveCaseApart(created);
        return created;
    }

    private string WindowsCaseDirectory()
    {
        string name = "aow-g722-" + Guid.NewGuid().ToString("N");
        string linux = "/tmp/" + name;
        string windows = RunTool(
            fileName: "wsl.exe",
            arguments: ["-e", "bash", "-lc", $"mkdir -p {linux} && wslpath -w {linux}"]);
        _caseMounts.Add((windows, null));
        ProveCaseApart(windows);
        return windows;
    }

    private string MacCaseDirectory()
    {
        string name = "aow-g722-" + Guid.NewGuid().ToString("N");
        string image = Path.Combine(Path.GetTempPath(), name + ".sparseimage");
        string mount = Path.Combine(Path.GetTempPath(), name);
        _ = Directory.CreateDirectory(mount);
        _caseMounts.Add((mount, image));
        _ = RunTool(
            fileName: "/usr/bin/hdiutil",
            arguments: ["create", "-size", "20m", "-fs", "Case-sensitive APFS", "-volname", name, "-type", "SPARSE", "-quiet", image]);
        _ = RunTool(
            fileName: "/usr/bin/hdiutil",
            arguments: ["attach", image, "-nobrowse", "-mountpoint", mount]);
        ProveCaseApart(mount);
        return mount;
    }

    private static string RunTool(string fileName, IReadOnlyList<string> arguments)
    {
        ProcessStartInfo start = new()
        {
            FileName = fileName,
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(start) ?? throw new InvalidOperationException($"{fileName} did not start.");
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            string detail = error.Length == 0 ? output : error;
            throw new InvalidOperationException(detail.Length == 0 ? $"{fileName} failed." : detail.Trim());
        }

        return output.Trim();
    }

    private static void DetachImage(string mount)
    {
        ProcessStartInfo start = new()
        {
            FileName = "/usr/bin/hdiutil",
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.ArgumentList.Add("detach");
        start.ArgumentList.Add(mount);
        start.ArgumentList.Add("-force");
        using Process? process = Process.Start(start);
        if (process is null)
        {
            return;
        }

        _ = process.StandardOutput.ReadToEnd();
        _ = process.StandardError.ReadToEnd();
        process.WaitForExit();
    }

    private static void ProveCaseApart(string directory)
    {
        string spelled = Path.Combine(directory, "Aa.txt");
        File.WriteAllText(spelled, contents: "A");
        Assert.False(File.Exists(Path.Combine(directory, "aa.txt")), userMessage: "The directory does not tell letter case apart.");
        File.Delete(spelled);
    }

    // Header 52, one outer entry, an empty GamePack table, and the CRC-32 the reader checks.
    internal static byte[] ReleaseFile()
    {
        byte[] file = new byte[60];
        file[0] = 52;
        file[4] = 4;
        "HSS"u8.CopyTo(file.AsSpan(5, length: 3));
        file[52] = 1;
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(56), value: Crc32.Compute(file.AsSpan(0, length: 56)));
        return file;
    }

    private static MemoryStream Zip(params (string Name, byte[] Body)[] files)
    {
        MemoryStream stream = new();
        using (ZipArchive zip = new(stream, mode: ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach ((string name, byte[] body) in files)
            {
                using Stream entry = zip.CreateEntry(name).Open();
                entry.Write(body);
            }
        }

        stream.Position = 0;
        return stream;
    }
}
