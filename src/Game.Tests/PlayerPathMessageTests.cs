using Aow.Formats;
using Aow.Formats.Tree;
using Aow.Game.Draw.Images;
using Aow.Game.Magic.Abilities;
using Aow.Game.Net;
using Aow.Game.Text;
using Aow.Game.UI.Dialogs;
using Aow.Platform;
using Aow.Platform.Import;
using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

/// <summary>Issue 809. A phone message names no folder. A desktop message stays the one it had.</summary>
[Collection("Engine")]
[EngineState]
public sealed class PlayerPathMessageTests
{
    [Fact]
    public void ADesktopMessageKeepsTheEarlierText()
    {
        using Home home = new();
        using IDisposable seen = RtlHost.IsolatePlayerSeesFiles(sees: true);
        foreach (Sample sample in Samples(home))
        {
            Assert.Equal(sample.Desktop(), sample.Actual());
        }
    }

    [Fact]
    public void APhoneMessageNamesNoFolder()
    {
        using Home home = new();
        using IDisposable seen = RtlHost.IsolatePlayerSeesFiles(sees: false);
        foreach (Sample sample in Samples(home))
        {
            string text = sample.Actual();
            if (sample.Name == "postmortem")
            {
                Assert.Equal(PortMessage.Format(InputFaultText.ContinuedWithSave, arguments: ["Postmortem/north.oasg"]), text);
                Assert.DoesNotContain(home.FolderName, text, comparisonType: StringComparison.OrdinalIgnoreCase);
                continue;
            }

            Assert.DoesNotContain("\\", text);
            Assert.DoesNotContain("/", text);
            Assert.DoesNotContain(home.FolderName, text, comparisonType: StringComparison.OrdinalIgnoreCase);
            if (sample.Name == "save")
            {
                Assert.Contains("north.oasg", text, comparisonType: StringComparison.Ordinal);
            }

            if (sample.Name == "email index")
            {
                Assert.Contains("egames.pfs", text, comparisonType: StringComparison.Ordinal);
            }

            if (sample.Name == "settings unread")
            {
                Assert.Equal(PortMessage.Translate(HostText.SettingsUnreadClosed), text);
            }
        }
    }

    private static List<Sample> Samples(Home home)
    {
        string disk = $"The disk is full at {home.Settings}";
        string saveFolder = Path.Combine(home.Player, "Save");
        string turn = Path.Combine(home.Player, "EmailIn", "turn.asg");
        string staged = Path.Combine(home.Player, "EmailIn", "turn.asg.openaow-incoming");
        string gameFile = Path.Combine(home.Root, "GameData", "Ability.pfs");
        string relative = Path.Combine("Text", "nl", "cut.po");
        string languageFolder = Path.Combine("Text", "nl");
        string lost = $"lost at {Path.Combine(home.Player, "notes.txt")}";
        return
        [
            new("settings unread", Actual: () => Shown(delegate
            {
                RtlHost.Settings = new FaultSettings(home.Settings, refused: null);
                MainForm.ShowPendingMessages();
            }), Desktop: () => PortMessage.Format(HostText.SettingsUnread, arguments: [home.Settings])),
            new("settings refused", Actual: () => Shown(delegate
            {
                RtlHost.Settings = new FaultSettings(unread: null, refused: (home.Settings, home.Settings + ".rejected"));
                MainForm.ShowPendingMessages();
            }), Desktop: () => PortMessage.Format(HostText.SettingsRefused, arguments: [home.Settings, home.Settings + ".rejected"])),
            new("stopped", Actual: () => HostSentences.Stopped(new IOException(disk), logFolder: home.Settings), Desktop: () =>
                $"{PortMessage.Translate(HostText.Stopped)}\n\n{disk}\n\n{PortMessage.Translate(HostText.LogFolder)}\n{home.Settings}"),
            new("folders", Actual: () => HostSentences.FoldersNotCreated(home.Settings, error: new IOException(disk)), Desktop: () =>
                $"{PortMessage.Format(HostText.FoldersNotCreated, arguments: [home.Settings])}\n\n{disk}"),
            new("folders inside", Actual: () => HostSentences.FoldersNotCreated(saveFolder, error: new IOException("The disk is full.")), Desktop: () =>
                $"{PortMessage.Format(HostText.FoldersNotCreated, arguments: [saveFolder])}\n\nThe disk is full."),
            new("draw", Actual: () => InputFault.DrawMessage(home.Log), Desktop: () => PortMessage.Format(InputFaultText.DrawLeftOutWithLog, arguments: [home.Log])),
            new("postmortem", Actual: () => InputFault.ContinuedMessage(Path.Combine(home.Player, "Postmortem", "north.oasg")), Desktop: () =>
                PortMessage.Format(InputFaultText.ContinuedWithSave, arguments: [Path.Combine(home.Player, "Postmortem", "north.oasg")])),
            new("save", Actual: () => AbilityRules.Format(GameText.CouldNotSaveFormat, arguments: [RtlHost.PlayerHostPath(home.Save)]), Desktop: () =>
                AbilityRules.Format(GameText.CouldNotSaveFormat, arguments: [home.Save])),
            new("email index", Actual: () => EmailGameControl.IndexMessage(PortText.EmailIndexUnread, path: home.Email), Desktop: () =>
                PortMessage.Format(PortText.EmailIndexUnread, arguments: [home.Email])),
            new("email outside", Actual: () => EmailGameControl.IndexMessage(PortText.EmailIndexDamaged, path: home.Settings), Desktop: () =>
                PortMessage.Format(PortText.EmailIndexDamaged, arguments: [home.Settings])),
            new("language file", Actual: () => new LanguageFileFault(PortText.LanguageFileBroken, RtlHost.PlayerFileName(relative), "3").Sentence(), Desktop: () =>
                PortMessage.Format(PortText.LanguageFileBroken, arguments: [relative, "3"])),
            new("language folder", Actual: () => RtlHost.PlayerSeesFiles
                ? new LanguageFileFault(PortText.LanguageWithoutFiles, "Nederlands", languageFolder).Sentence()
                : new LanguageFileFault(PortText.LanguageWithoutFilesClosed, "Nederlands").Sentence(), Desktop: () =>
                PortMessage.Format(PortText.LanguageWithoutFiles, arguments: ["Nederlands", languageFolder])),
            new("unseen", Actual: () => FileDialogWindow.UnseenFileText(home.Save) ?? "", Desktop: () =>
                $"{PortMessage.Translate(PortText.SaveFolderUnreadable)}\n{RtlHost.Files.HostPath(DelphiPaths.ExtractFilePath(home.Save))}"),
            new("dropped", Actual: () => Lines(home.Save, lost), Desktop: () => string.Join(separator: "\n", values:
            [
                PortMessage.Translate(PortText.DroppedObject),
                PortMessage.Format(PortText.DroppedObjectLine, arguments: ["Unit", "root.Units[0]", lost]),
                PortMessage.Translate(PortText.FullDroppedList),
            ])),
            new("import", Actual: () => ImportScreenText.Failure(new IOException(disk)), Desktop: () => $"The import failed.\n\n{disk}"),
            new("start", Actual: () => ImportScreenText.FailedStartMessage(new IOException(disk)), Desktop: () =>
                $"{PortMessage.Translate(HostText.NotStarted)}\n\n{disk}\n\n{PortMessage.Translate(HostText.FilesCanBeAddedAgain)}"),
            new("decode", Actual: () => GameBoundary.UnexpectedFileError(new IOException(disk), fileName: "a.ilb").Diagnostic.Message, Desktop: () =>
                "The file cannot be decoded: " + FormatDiagnostic.WithoutPath(new IOException(disk), fileName: "a.ilb")),
            new("program", Actual: () => AfterClear(() => GameBoundary.LoadDiagnostic(new InvalidOperationException(disk), fileName: home.Save, operation: "open").Message), Desktop: () =>
                $"The program failed to read the file: {disk}"),
            new("blame", Actual: () => AfterClear(delegate
            {
                GameReadFailures.Note(gameFile, reason: "cut");
                return GameBoundary.LoadDiagnostic(new InvalidOperationException("The disk is full."), fileName: home.Save, operation: "open").Message;
            }), Desktop: () => $"The game files are damaged or incomplete: {gameFile.Replace('/', '\\')}. The save was not read."),
            new("damaged files", Actual: () => AfterClear(delegate
            {
                GameReadFailures.Note(gameFile, reason: "cut");
                return ImportScreenText.DamagedFiles();
            }), Desktop: () => PortMessage.Format(HostText.GameFilesDamaged, arguments: [gameFile.Replace('/', '\\')])),
            new("sentence", Actual: () => new FormatDiagnostic(Codes.Corrupt, Message: disk) { Path = "root.Units[0]" }.PlayerSentence(), Desktop: () =>
                $"{disk} root.Units[0]."),
            new("attachment folder", Actual: () => RtlHost.PlayerText(PortText.AttachmentFolder, closed: PortText.AttachmentFolderClosed, path: home.Player), Desktop: () =>
                PortMessage.Format(PortText.AttachmentFolder, arguments: [home.Player])),
            new("attachment label", Actual: () => Pop3Dialog.AttachmentDirectoryLabelText("Attachment directory: %s", attachmentDirectory: home.Player), Desktop: () =>
                AbilityRules.Format("Attachment directory: %s", arguments: [home.Player])),
            new("attachment child", Actual: () => Pop3Dialog.AttachmentDirectoryLabelText("Attachment directory: %s", attachmentDirectory: Path.Combine(home.Player, "Attachments")), Desktop: () =>
                AbilityRules.Format("Attachment directory: %s", arguments: [Path.Combine(home.Player, "Attachments")])),
            new("staged", Actual: () => RtlHost.PlayerText(PortText.StagedCopyExists, closed: PortText.StagedCopyClosed, first: turn, second: staged), Desktop: () =>
                PortMessage.Format(PortText.StagedCopyExists, arguments: [turn, staged])),
            new("kept", Actual: () => RtlHost.PlayerText(PortText.KeptTurnFile, closed: PortText.KeptTurnClosed, path: turn), Desktop: () =>
                PortMessage.Format(PortText.KeptTurnFile, arguments: [turn])),
            new("picture", Actual: () => CustomImageLibrary.LoadErrorText(home.Save), Desktop: () => $"Error loading: {home.Save}"),
            new("picture outside", Actual: () => CustomImageLibrary.LoadErrorText(home.Settings), Desktop: () => $"Error loading: {home.Settings}"),
        ];
    }

    private static string Lines(string fileName, string lost)
    {
        DroppedObjectReport report = new(fileName);
        report.Dropped.Add(new DroppedObject("Unit", Path: "root.Units[0]", Message: lost, Error: new InvalidDataException("lost")));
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

    private sealed record Sample(string Name, Func<string> Actual, Func<string> Desktop);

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

        public Home()
        {
            Root = Path.Combine(Path.GetTempPath(), "openaow-g809");
            Player = Path.Combine(Root, FolderName);
            RtlHost.Files = new HomeFiles(Player);
            GameReadFailures.Clear();
        }

        public string Root { get; }

        public string Player { get; }

        public string FolderName => "PlayerHome";

        public string Settings => Path.Combine(Root, "Application Support", "OpenAoW", "settings.json");

        public string Save => Path.Combine(Player, "Save", "north.oasg");

        public string Email => Path.Combine(Player, "EmailIn", "egames.pfs");

        public string Log => Path.Combine(Root, "Application Support", "OpenAoW", "openaow.log");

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

        public string HostPath(string path) => Path.IsPathRooted(path) ? path : Path.Combine(home, path);
    }
}
