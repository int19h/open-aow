using Aow.Formats;
using Aow.Formats.Tree;
using Aow.Game.Draw.Images;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Saves;
using Aow.Game.Text;
using Aow.Game.UI.Dialogs;
using Aow.Platform;
using Aow.Platform.Import;
using Aow.Rtl.Localize;
using Microsoft.Extensions.Logging;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 809. A phone message names a file as the Files app shows it and no folder that its player cannot open. A desktop
/// message stays the one it had.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class PlayerPathMessageTests
{
    public static IEnumerable<object[]> TemporaryFolders()
    {
        const string shortName = "s";
        string longName = new('n', count: 90);
        yield return new object[] { shortName, '/' };
        yield return new object[] { longName, '/' };
        yield return new object[] { shortName, '\\' };
        yield return new object[] { longName, '\\' };
    }

    [Theory]
    [MemberData(nameof(TemporaryFolders))]
    public void ADesktopMessageKeepsTheEarlierText(string folder, char separator)
    {
        using Home home = new(MadeRoot(folder, separator: separator));
        using IDisposable seen = RtlHost.IsolatePlayerSeesFiles(sees: true);
        foreach (Sample sample in Samples(home))
        {
            Assert.Equal(sample.Desktop(), sample.Actual());
        }
    }

    [Theory]
    [MemberData(nameof(TemporaryFolders))]
    public void APhoneMessageNamesNoClosedFolder(string folder, char separator)
    {
        using Home home = new(MadeRoot(folder, separator: separator));
        using IDisposable seen = Phone(home);
        foreach (Sample sample in Samples(home))
        {
            Assert.Equal((sample.Name, sample.Phone), (sample.Name, sample.Actual()));
        }
    }

    [Theory]
    [InlineData("The network uses TCP/IP and stopped.")]
    [InlineData("The save failed on 12/31/2026.")]
    [InlineData("Half of the file, 1/2, was read.")]
    [InlineData("The rate is 10 km/h.")]
    [InlineData("The documents were damaged.")]
    [InlineData(@"The name has a \ in it.")]
    public void ASlashInATextIsNoPath(string reason)
    {
        using Home home = new();
        using IDisposable seen = Phone(home);
        InvalidOperationException error = new(reason);
        Assert.Equal(reason, PlayerFiles.Reason(error));
        Assert.Equal($"OpenAoW stopped.\n\n{reason}", HostSentences.Stopped(error));
        Assert.Equal(reason, FileErrorText.Sentence(new FormatDiagnostic(Codes.Corrupt, Message: reason) { File = home.Save }));
        Assert.Equal(reason, FileErrorText.Reason(new DroppedObject("Unit", Path: "root.Units[0]", Message: reason, error)));
    }

    [Fact]
    public void ARefusedValueWithASlashStays()
    {
        using Home home = new();
        using IDisposable seen = Phone(home);
        FormatDiagnostic diagnostic = new(Codes.Range, Message: "The value is out of range.") { File = home.Save, Path = "root.Rate", Value = "1/2" };
        Assert.Equal("The value is out of range. root.Rate. Value: 1/2.", FileErrorText.Sentence(diagnostic));
    }

    [Fact]
    public void AFinishedTextKeepsItsReasonAndLosesTheKnownFolders()
    {
        using Home home = new();
        using IDisposable seen = Phone(home);
        string inGame = Path.Combine(home.Game, "Release", "Ability.pfs");
        Assert.Equal("Save/north.oasg is cut.", PlayerFiles.WithoutFolders($"{home.Save} is cut."));
        Assert.Equal("'Save/north.oasg' is cut.", PlayerFiles.WithoutFolders($"'{home.Save.ToUpperInvariant()[..home.Player.Length]}{home.Save[home.Player.Length..]}' is cut."));
        Assert.Equal("Ability.pfs and settings.json are cut.", PlayerFiles.WithoutFolders($"{inGame} and {home.Settings} are cut."));
        string language = Path.Combine(home.Game, "Text", "nl", "cut.po");
        Assert.Equal("cut.po is cut.", PlayerFiles.WithoutFolders($"{language} is cut."));
        Assert.Equal("cut.po", LanguageFiles.ReportedName(language, tag: "nl"));
        Assert.Equal("Text/nl/cut.po is cut.", PlayerFiles.WithoutFolders($"{Path.Combine(home.Player, "Text", "nl", "cut.po")} is cut."));
        Assert.Equal("Text/nl/cut.po", LanguageFiles.ReportedName(Path.Combine(home.Player, "Text", "nl", "cut.po"), tag: "nl"));
        Assert.Equal("PlayerHome is not empty.", PlayerFiles.WithoutFolders($"{home.Player} is not empty."));
        Assert.Equal("PlayerHome2 is another folder.", PlayerFiles.WithoutFolders($"{home.Player}2 is another folder."));
        string other = Path.Combine(Path.GetTempPath(), "elsewhere", "map.oahm");
        Assert.Equal("map.oahm is cut.", PlayerFiles.WithoutFolders($"{other} is cut.", file: other));
    }

    [Theory]
    [InlineData("The font at /System/Library/Fonts/Example.ttc cannot be read.", "The font at Example.ttc cannot be read.")]
    [InlineData("The file '/usr/share/fonts/Example.ttc' is missing.", "The file 'Example.ttc' is missing.")]
    [InlineData("The file (/usr/share/fonts/Example.ttc) is missing.", "The file (Example.ttc) is missing.")]
    [InlineData("Read /usr/share/fonts/Example.ttc.", "Read Example.ttc.")]
    [InlineData("The network uses TCP/IP and stopped.", "The network uses TCP/IP and stopped.")]
    [InlineData("The save failed on 12/31/2026.", "The save failed on 12/31/2026.")]
    [InlineData("Half of the file, 1/2, was read.", "Half of the file, 1/2, was read.")]
    [InlineData("The rate is 10 km/h.", "The rate is 10 km/h.")]
    [InlineData("Read the page and/or the notes.", "Read the page and/or the notes.")]
    [InlineData("See https://example.com/fonts/Example.ttc for the notes.", "See https://example.com/fonts/Example.ttc for the notes.")]
    [InlineData("The folder /tmp stays.", "The folder /tmp stays.")]
    public void AFullPathOutsideTheKnownFoldersBecomesTheFileName(string text, string phone)
    {
        using Home home = new();
        using IDisposable seen = Phone(home);
        Assert.Equal(phone, PlayerFiles.WithoutFolders(text));
        Assert.Equal(phone, PlayerFiles.Reason(new InvalidOperationException(text)));
        using IDisposable desktop = RtlHost.IsolatePlayerSeesFiles(sees: true);
        Assert.Equal(text, PlayerFiles.WithoutFolders(text));
    }

    [Fact]
    public void ADrivePathOutsideTheKnownFoldersBecomesTheFileName()
    {
        using Home home = new();
        using IDisposable seen = Phone(home);
        string path = string.Concat("C:", "\\", "OpenAow", "\\", "Example.ttc");
        string text = "The font at " + path + " cannot be read.";
        Assert.Equal("The font at Example.ttc cannot be read.", PlayerFiles.WithoutFolders(text));
        Assert.Equal("The font at Example.ttc cannot be read.", PlayerFiles.Reason(new InvalidOperationException(text)));
        using IDisposable desktop = RtlHost.IsolatePlayerSeesFiles(sees: true);
        Assert.Equal(text, PlayerFiles.WithoutFolders(text));
    }

    [Fact]
    public void APhoneDoesNotNameTheListAsTheSettingsFile()
    {
        using Home home = new();
        using IDisposable seen = Phone(home);
        Assert.Equal(PortText.EmailIndexWithoutSettingsClosed, EmailGameControl.IndexMessage(PortText.EmailIndexWithoutSettings, path: home.Email));
        using IDisposable desktop = RtlHost.IsolatePlayerSeesFiles(sees: true);
        Assert.Equal(PortMessage.Format(PortText.EmailIndexWithoutSettings, arguments: [home.Email]), EmailGameControl.IndexMessage(PortText.EmailIndexWithoutSettings, path: home.Email));
    }

    [Fact]
    public void ARelativePathKeepsItsFolder()
    {
        using Home home = new();
        using IDisposable seen = Phone(home);
        Assert.Equal("Save/north.oasg", PlayerFiles.Name("Save/north.oasg"));
        Assert.Equal("Attachment directory: Save/north.oasg", Pop3Dialog.AttachmentDirectoryLabelText("Attachment directory: %s", attachmentDirectory: "Save/north.oasg"));
        using IDisposable desktop = RtlHost.IsolatePlayerSeesFiles(sees: true);
        Assert.Equal("Save/north.oasg", PlayerFiles.Name("Save/north.oasg"));
        Assert.Equal("Attachment directory: Save/north.oasg", Pop3Dialog.AttachmentDirectoryLabelText("Attachment directory: %s", attachmentDirectory: "Save/north.oasg"));
        // The game names a language file with the separator of the original on every system.
        string language = DelphiPaths.Combine(DelphiPaths.Combine(DelphiPaths.Combine(home.Game, name: "Text"), name: "nl"), name: "cut.po");
        Assert.Equal(Path.Combine("Text", "nl", "cut.po"), LanguageFiles.ReportedName(language, tag: "nl"));
    }

    [Fact]
    public void AClosedSentenceNamesTheFolderOfTheGame()
    {
        Assert.Equal("Check E-mail reads turn files only from a folder inside the folder of the game. In the e-mail settings, set the attachment directory to a folder there, for example Attachments, and let your mail program save turn attachments into that folder.", PortText.AttachmentFolderClosed);
        Assert.Equal("Attachment directory: a folder inside the folder of the game.", PortText.AttachmentDirectoryClosed);
        Assert.Equal("Check E-mail did not finish moving the turn file. The copy is still in the folder of the game.", PortText.KeptTurnClosed);
        Assert.DoesNotContain("Files", PortText.AttachmentFolderClosed, comparisonType: StringComparison.Ordinal);
        Assert.DoesNotContain("Files", PortText.AttachmentDirectoryClosed, comparisonType: StringComparison.Ordinal);
        Assert.DoesNotContain("Files", PortText.KeptTurnClosed, comparisonType: StringComparison.Ordinal);
    }

    [Fact]
    public void AFileOutsideTheFolderKeepsItsName()
    {
        using Home home = new();
        using IDisposable seen = Phone(home);
        Assert.Equal("settings.json", PlayerFiles.HostName(home.Settings));
        Assert.Equal("Save/north.oasg", PlayerFiles.HostName(home.Save));
        Assert.Equal("EmailOut/north.oasg", PlayerFiles.HostName(Path.Combine(home.Player, "EmailOut", "north.oasg")));
    }

    [Fact]
    public void ASystemErrorBecomesItsKindOnAPhone()
    {
        using Home home = new();
        using IDisposable seen = Phone(home);
        string quoted = $"The system says no to '{home.Settings}'.";
        Assert.Equal(PlayerFilesText.NoRight, PlayerFiles.Reason(new UnauthorizedAccessException(quoted)));
        Assert.Equal(PlayerFilesText.NotThere, PlayerFiles.Reason(new FileNotFoundException(quoted)));
        Assert.Equal(PlayerFilesText.NoSpace, PlayerFiles.Reason(FullDisk(quoted)));
        Assert.Equal(PlayerFilesText.NotReadOrWritten, PlayerFiles.Reason(new IOException(quoted, hresult: 5)));
        Assert.Equal("The game files cannot be written. The device needs about 400 MB of free space.\n\nThe device has no free space.", new GameImportException(ImportText.CannotBeWritten, innerException: FullDisk(quoted), showsReason: true).PlayerMessage);
        Assert.Equal("The game files cannot be written. The device needs about 400 MB of free space.", new GameImportException(ImportText.CannotBeWritten, innerException: new IOException(quoted, hresult: 5), showsReason: true).PlayerMessage);
    }

    [Fact]
    public void AnErrorOfThisSystemHasAKind()
    {
        string folder = Path.Combine(Path.GetTempPath(), "openaow-809-missing");
        Assert.Equal(SystemFailure.NotThere, SystemFailures.Of(Assert.ThrowsAny<Exception>(() => File.ReadAllBytes(Path.Combine(folder, "a.oasg")))));
        Assert.Equal(SystemFailure.NoRight, SystemFailures.Of(Assert.ThrowsAny<Exception>(static () => File.ReadAllBytes(Path.TrimEndingDirectorySeparator(Path.GetTempPath())))));
        Assert.Equal(SystemFailure.None, SystemFailures.Of(new IOException("The name of a folder belongs to a file.")));
    }

    [Theory]
    [MemberData(nameof(TemporaryFolders))]
    public void TheLogGetsWhatAPhoneLeavesOutOneTime(string folder, char separator)
    {
        using Home home = new(MadeRoot(folder, separator: separator));
        using IDisposable seen = Phone(home);
        using CollectedLines lines = new();
        using IDisposable logs = RtlHost.IsolateLoggerFactory(lines);
        _ = PlayerFiles.HostName(home.Save);
        Assert.Contains(home.Save, Assert.Single(lines.Taken()), comparisonType: StringComparison.Ordinal);
        _ = FileDialogWindow.UnseenFileText(home.Save);
        Assert.Contains(home.ParentOf(home.Save), Assert.Single(lines.Taken()), comparisonType: StringComparison.Ordinal);
        _ = Pop3Dialog.AttachmentDirectoryLabelText("Attachment directory: %s", attachmentDirectory: home.Settings);
        Assert.Contains(home.Settings, Assert.Single(lines.Taken()), comparisonType: StringComparison.Ordinal);
        _ = EmailGameControl.IndexMessage(PortText.EmailIndexDamaged, path: home.Settings);
        Assert.Contains(home.Settings, Assert.Single(lines.Taken()), comparisonType: StringComparison.Ordinal);
        _ = HostSentences.FoldersNotCreated(home.Settings, error: new IOException("refused"));
        string line = Assert.Single(lines.Taken());
        Assert.Contains(home.Settings, line, comparisonType: StringComparison.Ordinal);
        Assert.Contains("refused", line, comparisonType: StringComparison.Ordinal);
    }

    [Fact]
    public void AStartWithoutALogWritesToTheSystemLog()
    {
        using Home home = new();
        using IDisposable seen = Phone(home);
        using IDisposable logs = RtlHost.IsolateLoggerFactory(Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance);
        TextWriter previous = Console.Error;
        using StringWriter written = new();
        Console.SetError(written);
        try
        {
            _ = HostSentences.FoldersNotCreated(home.Settings, error: new IOException("refused\nagain"));
        }
        finally
        {
            Console.SetError(previous);
        }

        string line = Assert.Single(written.ToString().Split(Environment.NewLine, options: StringSplitOptions.RemoveEmptyEntries));
        Assert.Contains(home.Settings, line, comparisonType: StringComparison.Ordinal);
        Assert.Contains("refused again", line, comparisonType: StringComparison.Ordinal);
    }

    private static IOException FullDisk(string message) => new(message, hresult: OperatingSystem.IsWindows() ? unchecked((int)0x8007_0070) : 28);

    private static IDisposable Phone(Home home) => RtlHost.IsolatePlayerSeesFiles(sees: false, home.Root, home.Game, home.ParentOf(home.Settings));

    // A short root and a long one, with / and with \, so a dropped line is whole in one case and cut in the other.
    private static string MadeRoot(string folder, char separator)
    {
        string head = separator == '/' ? "/r" : string.Concat("C:", separator, "r");
        return string.Concat(head, separator, folder, separator, "g809");
    }

    // DroppedObjectReport cuts one object line at 120 characters and keeps the rest in the log.
    private static string DialogLine(string line)
    {
        const int lineLength = 120;
        return line.Length <= lineLength ? line : string.Concat(line.AsSpan(0, length: lineLength), "...");
    }

    private static List<Sample> Samples(Home home)
    {
        string disk = $"The disk is full at {home.Settings}";
        IOException full = FullDisk(disk);
        string turn = home.Append(home.Player, "EmailIn", "turn.asg");
        string staged = home.Append(home.Player, "EmailIn", "turn.asg.openaow-incoming");
        string gameFile = home.Append(home.Game, "Ability.pfs");
        string languageFolder = Path.Combine("Text", "nl");
        string relative = Path.Combine(languageFolder, "cut.po");
        string notes = home.Append(home.Player, "notes.txt");
        string lost = $"lost at {notes}";
        const string NotStarted = "The game did not start.\n\n", AddedAgain = "\n\nThe game files can be added again at the next start if they are the cause.";
        return
        [
            new("settings unread", Phone: HostText.SettingsUnreadClosed, Actual: () => Shown(delegate
            {
                RtlHost.Settings = new FaultSettings(home.Settings, refused: null);
                MainForm.ShowPendingMessages();
            }), Desktop: () => PortMessage.Format(HostText.SettingsUnread, arguments: [home.Settings])),
            new("settings refused", Phone: HostText.SettingsRefusedClosed, Actual: () => Shown(delegate
            {
                RtlHost.Settings = new FaultSettings(unread: null, refused: (home.Settings, home.Settings + ".rejected"));
                MainForm.ShowPendingMessages();
            }), Desktop: () => PortMessage.Format(HostText.SettingsRefused, arguments: [home.Settings, home.Settings + ".rejected"])),
            new("stopped", Phone: "OpenAoW stopped.\n\nThe device has no free space.", Actual: () => HostSentences.Stopped(full, logFolder: home.Settings), Desktop: () =>
                $"{PortMessage.Translate(HostText.Stopped)}\n\n{disk}\n\n{PortMessage.Translate(HostText.LogFolder)}\n{home.Settings}"),
            new("stopped by the program", Phone: "OpenAoW stopped.\n\nThe disk is full at settings.json", Actual: () => HostSentences.Stopped(new InvalidOperationException(disk)), Desktop: () =>
                $"{PortMessage.Translate(HostText.Stopped)}\n\n{disk}"),
            new("folders", Phone: HostText.FoldersNotCreatedClosed + "\n\nThe device has no free space.", Actual: () => HostSentences.FoldersNotCreated(home.Settings, error: full), Desktop: () =>
                $"{PortMessage.Format(HostText.FoldersNotCreated, arguments: [home.Settings])}\n\n{disk}"),
            new("save", Phone: "Could not save Save/north.oasg", Actual: () => AbilityRules.Format("Could not save %s", arguments: [PlayerFiles.HostName(home.Save)]), Desktop: () => $"Could not save {home.Save}"),
            new("save outside", Phone: "Could not save settings.json", Actual: () => AbilityRules.Format("Could not save %s", arguments: [PlayerFiles.HostName(home.Settings)]), Desktop: () => $"Could not save {home.Settings}"),
            new("postmortem", Phone: "The game hit an error and continued. A postmortem save was written to Postmortem/north.oasg.", Actual: () => InputFault.ContinuedMessage(home.Append(home.Player, "Postmortem", "north.oasg")), Desktop: () =>
                PortMessage.Format(InputFaultText.ContinuedWithSave, arguments: [home.Append(home.Player, "Postmortem", "north.oasg")])),
            new("draw", Phone: InputFaultText.DrawLeftOut, Actual: () => InputFault.DrawMessage(home.Log), Desktop: () =>
                PortMessage.Format(InputFaultText.DrawLeftOutWithLog, arguments: [home.Log])),
            new("email index", Phone: PortMessage.FormatEnglish(PortText.EmailIndexUnread, arguments: ["EmailIn/egames.pfs"]), Actual: () => EmailGameControl.IndexMessage(PortText.EmailIndexUnread, path: home.Email), Desktop: () =>
                PortMessage.Format(PortText.EmailIndexUnread, arguments: [home.Email])),
            new("email outside", Phone: PortText.EmailIndexDamagedClosed, Actual: () => EmailGameControl.IndexMessage(PortText.EmailIndexDamaged, path: home.Settings), Desktop: () =>
                PortMessage.Format(PortText.EmailIndexDamaged, arguments: [home.Settings])),
            new("language file", Phone: PortMessage.FormatEnglish(PortText.LanguageFileBroken, arguments: [relative, "3"]), Actual: () => new LanguageFileFault(PortText.LanguageFileBroken, relative, "3").Sentence(), Desktop: () =>
                PortMessage.Format(PortText.LanguageFileBroken, arguments: [relative, "3"])),
            new("unseen", Phone: PortText.SaveFolderUnreadable + "\nSave", Actual: () => FileDialogWindow.UnseenFileText(home.Save) ?? "", Desktop: () =>
                $"{PortMessage.Translate(PortText.SaveFolderUnreadable)}\n{RtlHost.Files.HostPath(home.ParentOf(home.Save) + home.Separator)}"),
            new("dropped", Phone: PortText.DroppedObjects.Singular + "\nUnit at root.Units[0]: lost at notes.txt", Actual: () => Listed(home.Save, lost, error: new InvalidDataException(lost)), Desktop: () => string.Join(separator: "\n", values:
            [
                PortMessage.FormatPlural(PortText.DroppedObjects, count: 1, arguments: [1]),
                DialogLine(PortMessage.Format(PortText.DroppedObjectLine, arguments: ["Unit", "root.Units[0]", lost])),
                PortMessage.Translate(PortText.FullDroppedList),
            ])),
            new("dropped by the system", Phone: PortText.DroppedObjects.Singular + "\nUnit at root.Units[0]: The system does not let the game use the file.", Actual: () => Listed(home.Save, lost, error: new UnauthorizedAccessException(lost)), Desktop: () => string.Join(separator: "\n", values:
            [
                PortMessage.FormatPlural(PortText.DroppedObjects, count: 1, arguments: [1]),
                DialogLine(PortMessage.Format(PortText.DroppedObjectLine, arguments: ["Unit", "root.Units[0]", lost])),
                PortMessage.Translate(PortText.FullDroppedList),
            ])),
            new("dropped preview", Phone: "The system does not let the game use the file.", Actual: () => FileErrorText.Reason(Dropped(lost, error: new UnauthorizedAccessException(lost))), Desktop: () => lost),
            new("import", Phone: "The import failed.\n\nThe device has no free space.", Actual: () => ImportScreenText.Failure(full), Desktop: () => $"The import failed.\n\n{disk}"),
            new("import refused", Phone: ImportText.CannotBeWritten + "\n\nThe device has no free space.", Actual: () => ImportScreenText.Failure(new GameImportException(ImportText.CannotBeWritten, innerException: full, showsReason: true)), Desktop: () => $"{ImportText.CannotBeWritten}\n\n{disk}"),
            new("start", Phone: $"{NotStarted}The device has no free space.{AddedAgain}", Actual: () => ImportScreenText.FailedStartMessage(full), Desktop: () => $"{NotStarted}{disk}{AddedAgain}"),
            new("decode", Phone: "The file cannot be read: The device has no free space.", Actual: () => FileErrorText.Sentence(GameBoundary.UnexpectedFileError(full, fileName: "a.ilb").Diagnostic), Desktop: () =>
                "The file cannot be decoded: " + FormatDiagnostic.WithoutPath(full, fileName: "a.ilb")),
            new("decode without a kind", Phone: FileErrorText.ReadFailed, Actual: () => FileErrorText.Sentence(GameBoundary.UnexpectedFileError(new IOException(disk, hresult: 5), fileName: "a.ilb").Diagnostic), Desktop: () =>
                "The file cannot be decoded: " + FormatDiagnostic.WithoutPath(full, fileName: "a.ilb")),
            new("program", Phone: "The program failed to read the file: The disk is full at settings.json", Actual: () => AfterClear(() => FileErrorText.Sentence(GameBoundary.LoadDiagnostic(new InvalidOperationException(disk), fileName: home.Save, operation: "open"))), Desktop: () =>
                $"The program failed to read the file: {disk}"),
            new("blame", Phone: "The game files are damaged or incomplete: Ability.pfs. The save was not read.", Actual: () => AfterClear(delegate
            {
                GameReadFailures.Note(gameFile, reason: "cut");
                return FileErrorText.Sentence(GameBoundary.LoadDiagnostic(new InvalidOperationException("The disk is full."), fileName: home.Save, operation: "open"));
            }), Desktop: () => $"The game files are damaged or incomplete: {gameFile.Replace('/', '\\')}. The save was not read."),
            new("damaged files", Phone: "The game files are damaged or incomplete: Ability.pfs.", Actual: () => AfterClear(delegate
            {
                GameReadFailures.Note(gameFile, reason: "cut");
                return ImportScreenText.DamagedFiles();
            }), Desktop: () => PortMessage.Format(HostText.GameFilesDamaged, arguments: [gameFile.Replace('/', '\\')])),
            new("sentence", Phone: "The disk is full at settings.json root.Units[0].", Actual: () => FileErrorText.Sentence(new FormatDiagnostic(Codes.Corrupt, Message: disk) { Path = "root.Units[0]" }), Desktop: () =>
                $"{disk} root.Units[0]."),
            new("dropped record", Phone: "The file cannot be read: The system does not let the game use the file. root.Units[0].", Actual: () => FileErrorText.Sentence(
                FileBoundary.RecordDropped(home.Save, profile: GameProfile.WorldMap, operation: "open", dropped: Dropped(lost, error: new UnauthorizedAccessException(lost))).Report.Error), Desktop: () => $"Unit at root.Units[0]: {lost}"),
            new("attachment folder", Phone: PortText.AttachmentFolderClosed, Actual: () => PlayerFiles.Sentence(PortText.AttachmentFolder, closed: PortText.AttachmentFolderClosed, paths: [home.Player]), Desktop: () =>
                PortMessage.Format(PortText.AttachmentFolder, arguments: [home.Player])),
            new("attachment label", Phone: PortText.AttachmentDirectoryClosed, Actual: () => Pop3Dialog.AttachmentDirectoryLabelText("Attachment directory: %s", attachmentDirectory: home.Player), Desktop: () =>
                AbilityRules.Format("Attachment directory: %s", arguments: [home.Player])),
            new("attachment child", Phone: "Attachment directory: Attachments", Actual: () => Pop3Dialog.AttachmentDirectoryLabelText("Attachment directory: %s", attachmentDirectory: home.Append(home.Player, "Attachments")), Desktop: () =>
                AbilityRules.Format("Attachment directory: %s", arguments: [home.Append(home.Player, "Attachments")])),
            new("staged", Phone: PortMessage.FormatEnglish(PortText.StagedCopyExists, arguments: ["EmailIn/turn.asg", "EmailIn/turn.asg.openaow-incoming"]), Actual: () => PlayerFiles.Sentence(PortText.StagedCopyExists, closed: PortText.StagedCopyClosed, paths: [turn, staged]), Desktop: () =>
                PortMessage.Format(PortText.StagedCopyExists, arguments: [turn, staged])),
            new("kept", Phone: PortMessage.FormatEnglish(PortText.KeptTurnFile, arguments: ["EmailIn/turn.asg"]), Actual: () => PlayerFiles.Sentence(PortText.KeptTurnFile, closed: PortText.KeptTurnClosed, paths: [turn]), Desktop: () =>
                PortMessage.Format(PortText.KeptTurnFile, arguments: [turn])),
            new("picture", Phone: "Error loading: Save/north.oasg", Actual: () => CustomImageLibrary.LoadErrorText(home.Save), Desktop: () => $"Error loading: {home.Save}"),
            new("picture outside", Phone: "Error loading: settings.json", Actual: () => CustomImageLibrary.LoadErrorText(home.Settings), Desktop: () => $"Error loading: {home.Settings}"),
        ];
    }

    private static DroppedObject Dropped(string message, Exception error) => new("Unit", Path: "root.Units[0]", message, error);

    private static string Listed(string fileName, string lost, Exception error)
    {
        DroppedObjectReport report = new(fileName);
        report.Dropped.Add(Dropped(lost, error));
        return string.Join(separator: "\n", values: report.Lines());
    }

    private static string Shown(Action show)
    {
        List<string> messages = [];
        Action<string> previous = LegacyApplication.MessageHandler;
        LegacyApplication.MessageHandler = messages.Add;
        try
        {
            show();
            return Assert.Single(messages);
        }
        finally
        {
            LegacyApplication.MessageHandler = previous;
        }
    }

    private static string AfterClear(Func<string> read)
    {
        GameReadFailures.Clear();
        return read();
    }

    private sealed record Sample(string Name, string Phone, Func<string> Actual, Func<string> Desktop);

    private sealed class CollectedLines : ILoggerFactory, ILogger
    {
        private readonly List<string> _lines = [];

        public string[] Taken()
        {
            string[] lines = [.. _lines];
            _lines.Clear();
            return lines;
        }

        public ILogger CreateLogger(string categoryName) => this;

        public void AddProvider(ILoggerProvider provider)
        {
        }

        public void Dispose()
        {
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => _lines.Add(formatter(state, exception));
    }

    private sealed class FaultSettings(string? unread, (string File, string Copy)? refused) : ISettingsStore
    {
        public object? Read(string key) => null;

        public void Write(string key, object value)
        {
        }

        public string? TakeUnreadFile()
        {
            string? file = unread;
            unread = null;
            return file;
        }

        public (string File, string Copy)? TakeRefusedFile()
        {
            (string File, string Copy)? pair = refused;
            refused = null;
            return pair;
        }
    }

    private sealed class Home : IDisposable
    {
        private readonly IFileSystem _files = RtlHost.Files;

        public Home(string? root = null)
        {
            Root = (root ?? Path.Combine(Path.GetTempPath(), "openaow-g809")).TrimEnd('\\', '/');
            RtlHost.Files = new HomeFiles(Player);
            GameReadFailures.Clear();
        }

        public string Root { get; }

        public char Separator => Root.Contains('\\') ? '\\' : '/';

        public string Player => Append(Root, "PlayerHome");

        public string Game => Append(Root, "GameData");

        public string Settings => Append(Root, "Application Support", "OpenAoW", "settings.json");

        public string Save => Append(Player, "Save", "north.oasg");

        public string Email => Append(Player, "EmailIn", "egames.pfs");

        public string Log => Append(Root, "Application Support", "OpenAoW", "openaow.log");

        public string Append(string directory, params string[] parts)
        {
            string path = directory;
            foreach (string part in parts)
            {
                path = path.Length > 0 && path[^1] != Separator ? string.Concat(path, Separator, part) : path + part;
            }

            return path;
        }

        public string ParentOf(string path)
        {
            int slash = path.LastIndexOfAny(['\\', '/']);
            return slash < 0 ? "" : path[..slash];
        }

        public void Dispose()
        {
            GameReadFailures.Clear();
            RtlHost.Files = _files;
        }
    }

    private sealed class HomeFiles(string home) : IFileSystem
    {
        public string CurrentDirectory => home;

        public string? UserDirectory => home;

        public string ExpandPath(string path) => path;

        public Stream Open(string path, FileOpenMode mode) => new MemoryStream();

        public bool FileExists(string path) => false;

        public bool DirectoryExists(string path) => false;

        public NamePresence PresenceOf(string path) => NamePresence.Unreadable;

        public bool DeleteFile(string path) => false;

        public bool RenameFile(string source, string target) => false;

        public bool CreateDirectory(string path) => false;

        public DateTime? LastWriteTime(string path) => null;

        public IEnumerable<RtlFileEntry> Enumerate(string directory) => [];

        public string HostPath(string path) => IsAbsolute(path) ? path : Path.Combine(home, path);

        // A drive path stays a host path on a system that does not use that separator.
        private static bool IsAbsolute(string path)
            => Path.IsPathRooted(path) || (path.Length > 0 && path[0] == '\\') || (path.Length >= 3 && path[1] == ':' && path[2] is '\\' or '/');
    }
}
