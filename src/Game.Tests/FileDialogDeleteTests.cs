using System.Reflection;
using Aow.Formats;
using Aow.Game.Events;
using Aow.Game.Saves;
using Aow.Game.Seats;
using Aow.Game.Session;
using Aow.Game.Text;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Graphics;
using Aow.Platform;
using Aow.Rtl.Localize;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 798. The load window and the save window delete a save the player owns.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class FileDialogDeleteTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"open-aow-delete-{Guid.NewGuid():N}");
    private readonly IFileSystem _previous = RtlHost.Files;

    public FileDialogDeleteTests()
    {
        _ = Directory.CreateDirectory(Path.Combine(_directory, "root", "Save"));
        _ = Directory.CreateDirectory(Path.Combine(_directory, "user", "Save"));
        _ = Directory.CreateDirectory(Path.Combine(_directory, "user", "EmailIn"));
    }

    public void Dispose()
    {
        RtlHost.Files = _previous;
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void TheButtonIsOffWithoutAPlayerSave()
    {
        WriteRoot("shipped.oasg");
        UseLayers();
        _ = WriteUser("keep.oasg");
        _ = Directory.CreateDirectory(Path.Combine(_directory, "user", "Save", "folder"));
        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;

        dialog.FindFiles();

        AssertOff(dialog);
        Select(dialog, name: "folder");
        AssertOff(dialog);
        Select(dialog, name: "shipped.oasg");
        AssertOff(dialog);
        dialog.Mode = FileDialogMode.SelectMap;
        Select(dialog, name: "keep.oasg");
        AssertOff(dialog);
        Assert.True(dialog.DeleteButton.Visible);
    }

    [Fact]
    public void TheButtonIsOnForAPlayerSaveAndAnAutosave()
    {
        UseLayers();
        _ = WriteUser("keep.oasg");
        _ = WriteUser("autosave.oasg");
        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;
        dialog.FindFiles();
        Select(dialog, name: "keep.oasg");
        AssertOn(dialog);
        dialog.Mode = FileDialogMode.Save;
        dialog.ShowDeleteButton();
        AssertOn(dialog);
        dialog.Mode = FileDialogMode.Load;
        Select(dialog, name: "autosave.oasg");
        AssertOn(dialog);
    }

    [Fact]
    public void TheButtonAsksTheSaveFolderOfTheService()
    {
        UseLayers();
        _ = WriteUser("keep.oasg");
        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;
        dialog.FindFiles();
        Select(dialog, name: "keep.oasg");
        AssertOn(dialog);
        IFileSystem layers = RtlHost.Files;
        Assert.True(layers.SetCurrentDirectory("..\\EmailIn"));
        string email = layers.CurrentDirectory;
        Assert.True(layers.SetCurrentDirectory("..\\Save"));
        RtlHost.Files = new OtherFolder(layers, folder: email);

        dialog.ShowDeleteButton();

        AssertOff(dialog);
        RtlHost.Files = layers;
        dialog.ShowDeleteButton();
        AssertOn(dialog);
    }

    [Fact]
    public void YesDeletesTheNamedSaveAndEnterEscapeAndNoDoNot()
    {
        UseLayers();
        string host = WriteUser("keep.oasg");
        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;
        dialog.Window.Visible = true;
        dialog.FindFiles();
        Select(dialog, name: "keep.oasg");
        dialog.AskToDelete();
        MessageDialog message = fixture.Message;
        Assert.Equal(PortMessage.Translate(PortText.DeleteSaveTitle), message.TitleLabel.Text);
        Assert.Contains(PortMessage.Format(PortText.DeleteSaveQuestion, arguments: ["keep.oasg"]), message.MessageMemo.Items.Text);
        Assert.True(File.Exists(host));

        _ = message.Window.CheckKeyDown(VirtualKey.Enter, shift: ShiftStates.None);
        Assert.True(File.Exists(host));
        Assert.False(message.Window.Visible);
        Assert.True(dialog.Window.Visible);

        dialog.AskToDelete();
        dialog.FileDialogKeyDown(VirtualKey.Escape, shift: ShiftStates.None);
        Assert.True(File.Exists(host));
        Assert.True(dialog.Window.Visible);
        Assert.False(message.Window.Visible);

        dialog.AskToDelete();
        message.NoBtnClick();
        Assert.True(File.Exists(host));

        dialog.AskToDelete();
        message.YesBtnClick();
        Assert.False(File.Exists(host));
        Assert.False(message.OKPanel.Visible);
    }

    [Fact]
    public void EnterAndEscapeDoNotAnswerALaterQuestion()
    {
        UseLayers();
        string host = WriteUser("keep.oasg");
        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;
        dialog.Window.Visible = true;
        dialog.FindFiles();
        Select(dialog, name: "keep.oasg");
        dialog.AskToDelete();
        MessageDialog message = fixture.Message;
        _ = message.Window.CheckKeyDown(VirtualKey.Escape, shift: ShiftStates.None);
        Assert.False(message.Window.Visible);
        Assert.True(File.Exists(host));

        MessageEventLog later = new(null, holder: dialog.UI.Engine)
        {
            Title = "Keep the file",
            Buttons = MessageEventLogButtons.YesNo,
            Layout = MessageEventLogLayout.Normal,
        };
        later.Message.Text = "A different question";
        MessageDialog.ShowMessageEvent(message, eventLog: later, done: _ => { });
        Assert.True(message.Window.Visible);
        Assert.Equal(PressedEventLogButton.None, later.PressedButton);

        _ = message.Window.CheckKeyDown(VirtualKey.Enter, shift: ShiftStates.None);
        _ = message.Window.CheckKeyDown(VirtualKey.Escape, shift: ShiftStates.None);
        dialog.DeleteQuestionKey(sender: null, args: new() { Key = VirtualKey.Enter, Shift = ShiftStates.None });

        Assert.True(message.Window.Visible);
        Assert.Equal(PressedEventLogButton.None, later.PressedButton);
        Assert.True(dialog.Window.Visible);
        Assert.True(File.Exists(host));
    }

    [Fact]
    public void AQuestionThatStaysOpenDoesNotDelete()
    {
        UseLayers();
        string host = WriteUser("keep.oasg");
        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;
        dialog.FindFiles();
        Select(dialog, name: "keep.oasg");
        dialog.AskToDelete();
        dialog.AskToDelete();
        dialog.DeleteButClick();
        dialog.FileDialogKeyDown(VirtualKey.Space, shift: ShiftStates.None);

        Assert.True(File.Exists(host));
        Assert.True(fixture.Message.Window.Visible);
        Assert.True(fixture.Message.YesNoPanel.Visible);
    }

    [Fact]
    public void TheDeleteKeyAsksUnlessTheNameFieldEdits()
    {
        UseLayers();
        string host = WriteUser("keep.oasg");
        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;
        dialog.Mode = FileDialogMode.Save;
        dialog.FindFiles();
        Select(dialog, name: "keep.oasg");
        Edit edit = dialog.SaveFileNameEdit;
        edit.Text = "ab";
        edit.FirstChar = 1;
        edit.Editable = true;
        edit.Redraw = true;
        edit.Visible = true;
        edit.Valid = true;
        fixture.Message.YesNoPanel.Visible = false;
        fixture.Message.Window.Visible = false;

        _ = edit.CheckKeyDown(VirtualKey.Delete, shift: ShiftStates.None);
        dialog.FileDialogKeyDown(VirtualKey.Delete, shift: ShiftStates.None);

        Assert.Equal(expected: "b", actual: edit.Text);
        Assert.False(fixture.Message.YesNoPanel.Visible);
        Assert.False(fixture.Message.Window.Visible);
        Assert.True(File.Exists(host));

        Select(dialog, name: "keep.oasg");
        edit.Redraw = false;
        edit.Text = "ab";
        dialog.FileDialogKeyDown(VirtualKey.Delete, shift: ShiftStates.None);

        Assert.Equal(expected: "ab", actual: edit.Text);
        Assert.True(fixture.Message.Window.Visible);
        Assert.Contains("keep.oasg", fixture.Message.MessageMemo.Items.Text);
    }

    [Fact]
    public void TheButtonDeletesWithoutAKey()
    {
        UseLayers();
        string host = WriteUser("keep.oasg");
        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;
        dialog.FindFiles();
        Select(dialog, name: "keep.oasg");

        dialog.DeleteButClick();
        fixture.Message.YesBtnClick();

        Assert.False(File.Exists(host));
    }

    [Fact]
    public void TheNextSaveIsSelectedAndTheListStays()
    {
        UseLayers();
        _ = WriteUser("a.oasg");
        _ = WriteUser("b.oasg");
        _ = WriteUser("c.oasg");
        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;
        dialog.FindFiles();
        Select(dialog, name: "b.oasg");
        dialog.FileList.ListOffset = 1;
        dialog.SaveList.ListOffset = 1;
        dialog.DateList.ListOffset = 1;

        dialog.AskToDelete();
        fixture.Message.YesBtnClick();

        Assert.Equal(expected: "c.oasg", actual: dialog.SaveFileNameEdit.Text);
        Assert.Equal(expected: 1, actual: dialog.FileList.ListOffset);
        Assert.Equal(expected: 1, actual: dialog.SaveScrollBar.Position);
        Assert.False(File.Exists(Path.Combine(_directory, "user", "Save", "b.oasg")));
        Assert.True(dialog.DeleteButton.CaptureInput);

        Select(dialog, name: "c.oasg");
        dialog.AskToDelete();
        fixture.Message.YesBtnClick();

        Assert.Equal(expected: "a.oasg", actual: dialog.SaveFileNameEdit.Text);
    }

    [Fact]
    public void AnInstalledFileOfTheSameNameStaysAndTheButtonTurnsOff()
    {
        WriteRoot("twin.oasg");
        UseLayers();
        _ = WriteUser("twin.oasg");
        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;
        dialog.FindFiles();
        Select(dialog, name: "twin.oasg");
        AssertOn(dialog);

        dialog.AskToDelete();
        fixture.Message.YesBtnClick();

        Assert.False(File.Exists(Path.Combine(_directory, "user", "Save", "twin.oasg")));
        Assert.True(File.Exists(Path.Combine(_directory, "root", "Save", "twin.oasg")));
        Assert.False(File.Exists(Path.Combine(_directory, "user", LayeredFileSystem.DeletedFolderName, "Save", "twin.oasg")));
        Assert.Equal(expected: "root", actual: RtlHost.Files.Layer(GameName("twin.oasg")));
        Assert.True(dialog.FileList.Items.IndexOf("twin.oasg") >= 0);
        Assert.Equal(expected: "twin.oasg", actual: dialog.SaveFileNameEdit.Text);
        AssertOff(dialog);
    }

    [Fact]
    public void TheCompanionGoesWithTheSaveAndAnotherCompanionStays()
    {
        UseLayers();
        _ = WriteUser("keep.oasg");
        _ = WriteUser("keep.oasg" + PlayerSaves.CompanionSuffix);
        _ = WriteUser("other.oasg" + PlayerSaves.CompanionSuffix);
        WriteRoot("keep.oasg" + PlayerSaves.CompanionSuffix);
        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;
        dialog.FindFiles();
        Select(dialog, name: "keep.oasg");
        dialog.AskToDelete();
        fixture.Message.YesBtnClick();

        string save = Path.Combine(_directory, "user", "Save");
        Assert.False(File.Exists(Path.Combine(save, "keep.oasg")));
        Assert.False(File.Exists(Path.Combine(save, "keep.oasg" + PlayerSaves.CompanionSuffix)));
        Assert.True(File.Exists(Path.Combine(save, "other.oasg" + PlayerSaves.CompanionSuffix)));
        Assert.True(File.Exists(Path.Combine(_directory, "root", "Save", "keep.oasg" + PlayerSaves.CompanionSuffix)));
        Assert.False(File.Exists(Path.Combine(_directory, "user", LayeredFileSystem.DeletedFolderName, "Save", "keep.oasg" + PlayerSaves.CompanionSuffix)));
    }

    [SkippableFact]
    public void ARefusedDeleteShowsTheReasonAndChangesNothing()
    {
        UseLayers();
        string host = WriteUser("kept.oasg");
        _ = WriteUser("other.oasg");
        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;
        dialog.FindFiles();
        Select(dialog, name: "kept.oasg");
        _ = WriteUser("later.oasg");
        using RefusedFile refused = new(host);
        Skip.If(!refused.Effective, reason: "This host ignores the mode that refuses a delete, as a root account does.");

        dialog.AskToDelete();
        fixture.Message.YesBtnClick();

        Assert.True(File.Exists(host));
        Assert.True(File.Exists(Path.Combine(_directory, "user", "Save", "other.oasg")));
        Assert.True(dialog.FileList.Items.IndexOf("later.oasg") >= 0);
        Assert.True(fixture.Message.Window.Visible);
        Assert.True(fixture.Message.OKPanel.Visible);
        Assert.Contains(refused.Reason, fixture.Message.MessageMemo.Items.Text);
    }

    [SkippableFact]
    public void AFileInUseShowsTheReasonAndChangesNothing()
    {
        Skip.If(!OperatingSystem.IsWindows(), reason: "A share of none is the Windows refusal.");
        UseLayers();
        string host = WriteUser("busy.oasg");
        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;
        dialog.FindFiles();
        Select(dialog, name: "busy.oasg");
        _ = WriteUser("later.oasg");
        using FileStream held = new(host, mode: FileMode.Open, access: FileAccess.Read, share: FileShare.None);
        Exception? sample = Record.Exception(() => File.Delete(host));
        Assert.NotNull(sample);
        Assert.True(sample is IOException or UnauthorizedAccessException, userMessage: sample.GetType().Name);

        dialog.AskToDelete();
        fixture.Message.YesBtnClick();

        Assert.True(File.Exists(host));
        Assert.True(dialog.FileList.Items.IndexOf("later.oasg") >= 0);
        Assert.True(fixture.Message.Window.Visible);
        Assert.True(fixture.Message.OKPanel.Visible);
        Assert.Contains(PlayerFiles.Reason(sample), fixture.Message.MessageMemo.Items.Text);
        _ = held.Length;
    }

    [Fact]
    public void AFileThatIsAlreadyGoneIsReread()
    {
        UseLayers();
        string host = WriteUser("gone.oasg");
        _ = WriteUser("stay.oasg");
        string game = GameName("gone.oasg");
        File.Delete(host);
        Exception? error = Record.Exception(() => PlayerSaves.Delete(RtlHost.Files, path: game));
        Assert.Null(error);

        _ = WriteUser("gone.oasg");
        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;
        dialog.FindFiles();
        Select(dialog, name: "gone.oasg");
        dialog.ScenarioPlayersLabel.Text = "kept";
        RtlHost.Files = new GoneAtDelete(RtlHost.Files, host: host);

        dialog.AskToDelete();
        fixture.Message.YesBtnClick();

        Assert.False(File.Exists(host));
        Assert.False(fixture.Message.Window.Visible);
        Assert.False(fixture.Message.OKPanel.Visible);
        Assert.NotEqual(expected: "kept", actual: dialog.ScenarioPlayersLabel.Text);
        Assert.Equal(expected: "stay.oasg", actual: dialog.SaveFileNameEdit.Text);
    }

    [Fact]
    public void AMissingFolderShowsTheSystemReason()
    {
        UseLayers();
        _ = WriteUser("gone.oasg");
        WriteRoot("shipped.oasg");
        string game = GameName("gone.oasg");
        string folder = Path.Combine(_directory, "user", "Save");
        Directory.Delete(folder, recursive: true);
        DirectoryNotFoundException thrown = Assert.Throws<DirectoryNotFoundException>(() => PlayerSaves.Delete(RtlHost.Files, path: game));
        DirectoryNotFoundException sample = SampleMissingFolder(folder);
        Assert.Equal(expected: sample.Message, actual: thrown.Message);
        Assert.Contains(" ", thrown.Message);
        Assert.True(File.Exists(Path.Combine(_directory, "root", "Save", "shipped.oasg")));

        _ = Directory.CreateDirectory(folder);
        _ = WriteUser("stay.oasg");
        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;
        dialog.FindFiles();
        Select(dialog, name: "stay.oasg");
        _ = WriteUser("later.oasg");
        RtlHost.Files = new ThrowsOnDelete(RtlHost.Files, message: sample.Message);

        dialog.AskToDelete();
        fixture.Message.YesBtnClick();

        Assert.True(File.Exists(Path.Combine(folder, "stay.oasg")));
        Assert.True(dialog.FileList.Items.IndexOf("later.oasg") >= 0);
        Assert.Contains(sample.Message, fixture.Message.MessageMemo.Items.Text);
    }

    [Fact]
    public void AFileOutsideTheSaveFolderIsRefused()
    {
        UseLayers();
        string nested = Path.Combine(_directory, "user", "Save", "nested", "x.oasg");
        _ = Directory.CreateDirectory(Path.GetDirectoryName(nested)!);
        File.WriteAllBytes(nested, bytes: [1]);
        string mail = Path.Combine(_directory, "user", "EmailIn", "mail.oasg");
        File.WriteAllBytes(mail, bytes: [1]);

        _ = Assert.Throws<UnauthorizedAccessException>(() => PlayerSaves.Delete(RtlHost.Files, path: GameName("nested\\x.oasg")));
        Assert.True(File.Exists(nested));
        Assert.True(RtlHost.Files.SetCurrentDirectory("..\\EmailIn"));
        _ = Assert.Throws<UnauthorizedAccessException>(() => PlayerSaves.Delete(RtlHost.Files, path: GameName("mail.oasg")));
        Assert.True(File.Exists(mail));
    }

    [SkippableFact]
    public void ALinkOutOfTheFolderIsRefused()
    {
        UseLayers();
        string outside = Path.Combine(_directory, "outside.oasg");
        File.WriteAllBytes(outside, bytes: [1]);
        string link = Path.Combine(_directory, "user", "Save", "link.oasg");
        bool created = false;
        try
        {
            _ = File.CreateSymbolicLink(link, pathToTarget: outside);
            created = true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            created = false;
        }

        Skip.If(!created, reason: "The host refused to create a link.");
        Exception? refused = Record.Exception(() => PlayerSaves.Delete(RtlHost.Files, path: GameName("link.oasg")));
        Assert.NotNull(refused);
        Assert.True(File.Exists(outside));
        Assert.True(File.Exists(link));
    }

    [Fact]
    public void TheNextAutosaveIsWrittenAfterADelete()
    {
        using DialogReviewFold3Tests.RunningGame game = DialogReviewFold3Tests.RunningGame.Open();
        _ = game.InstallScenario("played.oasg", day: 4);
        game.Engine.StrategicMap.SetupPlayerControl(PlayMode.Simultaneous, connection: PlayerConnectionType.Local);
        Assert.NotNull(game.Engine.StrategicMap.PlayerControl);
        game.Engine.StrategicMap.PlayerControl.AutoSave();
        string autoName = "autosave" + FileBoundary.WriteExtension(DocumentKind.Save);
        string host = Path.Combine(game.SaveDirectory, autoName);
        Assert.True(File.Exists(host), userMessage: "the first autosave");
        Assert.True(RtlHost.Files.SetCurrentDirectory("Save"));
        PlayerSaves.Delete(RtlHost.Files, path: GameName(autoName));
        Assert.False(File.Exists(host));

        game.Engine.StrategicMap.PlayerControl.AutoSave();

        Assert.True(File.Exists(host), userMessage: "the next autosave");
        Assert.False(File.Exists(Path.Combine(game.User, LayeredFileSystem.DeletedFolderName, "Save", autoName)));
    }

    [Fact]
    public void TheRunningGameGoesOnWhenItsSaveIsDeleted()
    {
        using DialogReviewFold3Tests.RunningGame game = DialogReviewFold3Tests.RunningGame.Open();
        string host = game.InstallScenario("played.oasg", day: 6);
        StrategicMap map = game.Engine.StrategicMap;
        string remembered = map.FileName;
        Assert.True(RtlHost.Files.SetCurrentDirectory("Save"));
        PlayerSaves.Delete(RtlHost.Files, path: GameName("played.oasg"));

        Assert.False(File.Exists(host));
        Assert.Equal(expected: 6, actual: map.Day);
        Assert.Equal(expected: remembered, actual: map.FileName);
        game.NextFrames(2);
        Assert.Same(map, game.Engine.StrategicMap);
        Assert.Equal(expected: 6, actual: map.Day);
    }

    [Fact]
    public void LoadLastSaveSurvivesAFileThatIsGone()
    {
        using DialogReviewFold3Tests.RunningGame game = DialogReviewFold3Tests.RunningGame.Open();
        string host = game.InstallScenario("last.oasg", day: 3);
        game.FileDialog.FileDialogWindowCreate();
        game.FileDialog.LastFileName = host;
        Assert.True(RtlHost.Files.SetCurrentDirectory("Save"));
        PlayerSaves.Delete(RtlHost.Files, path: GameName("last.oasg"));

        StrategicMap map = game.Engine.StrategicMap;
        Exception? error = Record.Exception(() => FileDialogWindow.OpenSelectedGame(game.FileDialog));

        Assert.Null(error);
        Assert.Same(map, game.Engine.StrategicMap);
        Assert.Equal(expected: 3, actual: map.Day);
        Assert.False(General.LoadGame(game.General, name: host).Loaded);
        Assert.Same(map, game.Engine.StrategicMap);
        Assert.Equal(expected: 3, actual: map.Day);
        Assert.Equal(expected: host, actual: game.FileDialog.LastFileName);
    }

    [Fact]
    public void ACompanionThatStaysIsLoggedAndDoesNotCountForTheNextSave()
    {
        UseLayers();
        string host = WriteUser("keep.oasg");
        File.WriteAllBytes(host, bytes: [1, 2, 3]);
        string companion = host + PlayerSaves.CompanionSuffix;
        FileSeatStore store = new(() => Path.Combine(_directory, "journal.jsonl"));
        store.Save(GameName("keep.oasg"), checkpoint: new SeatCheckpoint
        {
            Seat = 1,
            IsTakenOver = false,
            Clock = new SeatClock { RandomSeed = 4, TokenCounter = 5, Round = 6 },
            Sightings = "",
            Journal = [],
        });
        Assert.True(File.Exists(companion));

        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;
        dialog.FindFiles();
        Select(dialog, name: "keep.oasg");
        RtlHost.Files = new CompanionStays(RtlHost.Files, companion: GameName("keep.oasg") + PlayerSaves.CompanionSuffix);
        WarningLogger logger = new();
        using IDisposable scope = logger.Isolate();

        dialog.AskToDelete();
        fixture.Message.YesBtnClick();

        Assert.False(File.Exists(host));
        Assert.True(File.Exists(companion));
        Assert.False(fixture.Message.Window.Visible);
        Assert.False(fixture.Message.OKPanel.Visible);
        Assert.True(dialog.FileList.Items.IndexOf("keep.oasg") < 0);
        Assert.Contains(logger.Texts, text => text.Contains("Fallback", comparisonType: StringComparison.Ordinal));
        _ = scope;

        File.WriteAllBytes(host, bytes: [9, 9, 9]);
        (SeatCheckpoint? play, string? problem) = store.Load(GameName("keep.oasg"));
        Assert.Null(play);
        Assert.NotNull(problem);
        Assert.Contains("another save", problem);
    }

    [Fact]
    public void AClickBesideTheQuestionStaysOnTheQuestion()
    {
        UseLayers();
        _ = WriteUser("a.oasg");
        _ = WriteUser("b.oasg");
        _ = WriteUser("c.oasg");
        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;
        MessageDialog message = fixture.Message;
        WindowManager manager = new(null);
        dialog.UI.General.Manager = manager;
        dialog.Window.SetOwner(manager);
        message.Window.SetOwner(manager);
        dialog.Window.Priority = 300;
        message.Window.Priority = 600;
        dialog.Window.Modal = true;
        message.Window.Modal = true;
        dialog.Window.Valid = true;
        message.Window.Valid = true;
        message.Window.Visible = false;
        Place(dialog.Window, left: 0, top: 0, width: 532, height: 363);
        Place(message.Window, left: 250, top: 200, width: 120, height: 80);
        Place(dialog.FileList, left: 20, top: 40, width: 200, height: 120);
        dialog.FileList.CaptureInput = true;
        dialog.FileList.SetOwner(dialog.Window);
        dialog.FileList.ItemHeight = 10;
        FieldInfo textOnly = typeof(ListBox).GetField("_textOnly", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)!;
        textOnly.SetValue(dialog.FileList, value: 1);
        int openClicks = 0;
        int sortClicks = 0;
        int cancelClicks = 0;
        dialog.OpenButton.Clicked += (_, _) => openClicks++;
        dialog.OpenButton.CaptureInput = true;
        Place(dialog.OpenButton, left: 53, top: 326, width: 122, height: 27);
        dialog.OpenButton.SetOwner(dialog.Window);
        Button cancel = new(null);
        cancel.Clicked += (_, _) =>
        {
            cancelClicks++;
            dialog.CloseClick();
        };
        cancel.CaptureInput = true;
        Place(cancel, left: 205, top: 326, width: 122, height: 27);
        cancel.SetOwner(dialog.Window);
        Button sort = new(null);
        sort.Clicked += (_, _) =>
        {
            sortClicks++;
            dialog.SortByName();
        };
        sort.CaptureInput = true;
        Place(sort, left: 20, top: 300, width: 80, height: 20);
        sort.SetOwner(dialog.Window);
        dialog.Window.Visible = true;

        dialog.FindFiles();
        Select(dialog, name: "b.oasg");
        int row = dialog.FileList.Items.IndexOf("c.oasg");
        Assert.True(row >= 0, userMessage: "c.oasg");
        Click(manager, x: 30, y: dialog.FileList.WinTop + (row * dialog.FileList.ItemHeight) + 1);
        Assert.Equal(expected: "c.oasg", actual: RowText(dialog));
        Click(manager, x: 80, y: 340);
        Assert.Equal(expected: 1, actual: openClicks);
        Select(dialog, name: "b.oasg");
        openClicks = 0;

        dialog.AskToDelete();

        Assert.Equal(expected: message.Window.Priority, actual: manager.OverlayPriority);
        Assert.Equal(expected: message.Window.Priority, actual: manager.PendingOverlayPriority);
        Click(manager, x: 30, y: 65);
        Click(manager, x: 80, y: 340);
        Click(manager, x: 230, y: 340);
        Click(manager, x: 30, y: 310);
        Assert.Equal(expected: "b.oasg", actual: RowText(dialog));
        Assert.Equal(expected: 0, actual: openClicks);
        Assert.Equal(expected: 0, actual: cancelClicks);
        Assert.Equal(expected: 0, actual: sortClicks);
        Assert.True(dialog.Window.Visible);
        Assert.True(File.Exists(Path.Combine(_directory, "user", "Save", "b.oasg")));

        message.NoBtnClick();

        Assert.Equal(expected: 0, actual: manager.OverlayPriority);
        Assert.Equal(expected: 0, actual: manager.PendingOverlayPriority);
        Click(manager, x: 80, y: 340);
        Assert.Equal(expected: 1, actual: openClicks);
    }

    [Fact]
    public void TheQuestionRestoresTheOverlayItRaised()
    {
        UseLayers();
        _ = WriteUser("keep.oasg");
        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;
        WindowManager manager = Attach(dialog, message: fixture.Message);
        manager.RestoreOverlay(WindowManager.ModalOverlayPriority, pending: WindowManager.ModalOverlayPriority);
        dialog.FindFiles();
        Select(dialog, name: "keep.oasg");

        dialog.AskToDelete();

        Assert.Equal(expected: fixture.Message.Window.Priority, actual: manager.OverlayPriority);
        Assert.Equal(expected: fixture.Message.Window.Priority, actual: manager.PendingOverlayPriority);
        fixture.Message.NoBtnClick();
        Assert.Equal(expected: WindowManager.ModalOverlayPriority, actual: manager.OverlayPriority);
        Assert.Equal(expected: WindowManager.ModalOverlayPriority, actual: manager.PendingOverlayPriority);
        Assert.True(File.Exists(Path.Combine(_directory, "user", "Save", "keep.oasg")));
    }

    [Fact]
    public void TheQuestionLeavesACoverThatArrivedWhileItWasUp()
    {
        UseLayers();
        string host = WriteUser("keep.oasg");
        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;
        WindowManager manager = Attach(dialog, message: fixture.Message);
        dialog.FindFiles();
        Select(dialog, name: "keep.oasg");
        dialog.AskToDelete();
        int cover = fixture.Message.Window.Priority;
        Assert.Equal(expected: cover, actual: manager.OverlayPriority);
        Assert.Equal(expected: cover, actual: manager.PendingOverlayPriority);

        manager.OverlayPriority = WindowManager.LoadOverlayPriority;
        fixture.Message.NoBtnClick();

        Assert.Equal(expected: WindowManager.LoadOverlayPriority, actual: manager.PendingOverlayPriority);
        Assert.Equal(expected: cover, actual: manager.OverlayPriority);
        Assert.True(File.Exists(host));

        // A pending cover at the load value would keep the next question from rising.
        manager.RestoreOverlay(applied: 0, pending: 0);
        dialog.AskToDelete();
        manager.RestoreOverlay(WindowManager.LoadOverlayPriority, pending: WindowManager.LoadOverlayPriority);
        fixture.Message.NoBtnClick();
        Assert.Equal(expected: WindowManager.LoadOverlayPriority, actual: manager.OverlayPriority);
        Assert.Equal(expected: WindowManager.LoadOverlayPriority, actual: manager.PendingOverlayPriority);
        Assert.True(File.Exists(host));
    }

    [Fact]
    public void ClosingTheFileWindowAnswersTheShownQuestionNo()
    {
        UseLayers();
        string host = WriteUser("keep.oasg");
        _ = WriteUser("other.oasg");
        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;
        dialog.Window.Hidden += (_, _) => dialog.FileDialogHide();
        dialog.Window.Visible = true;
        dialog.FindFiles();
        Select(dialog, name: "keep.oasg");
        dialog.AskToDelete();

        dialog.Window.Visible = false;

        if (fixture.Message.Window.Visible && fixture.Message.YesNoPanel.Visible)
        {
            fixture.Message.YesBtnClick();
        }

        Assert.True(File.Exists(host));
        Assert.False(fixture.Message.Window.Visible);
        Assert.True(dialog.FileList.Items.IndexOf("other.oasg") >= 0);
    }

    [Fact]
    public void ClosingTheFileWindowAnswersAWaitingQuestionNo()
    {
        UseLayers();
        string host = WriteUser("keep.oasg");
        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;
        dialog.Window.Hidden += (_, _) => dialog.FileDialogHide();
        dialog.Window.Visible = true;
        dialog.FindFiles();
        Select(dialog, name: "keep.oasg");
        MessageDialog.ShowNotice(fixture.Message, "a notice");
        dialog.AskToDelete();

        dialog.Window.Visible = false;
        if (fixture.Message.Window.Visible && fixture.Message.OKPanel.Visible)
        {
            fixture.Message.OKBtnClick();
        }

        Assert.True(File.Exists(host));
        Assert.False(fixture.Message.YesNoPanel.Visible);
    }

    [Fact]
    public void ASecondDeleteWhileTheQuestionWaitsDoesNothing()
    {
        UseLayers();
        string host = WriteUser("keep.oasg");
        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;
        dialog.Window.Visible = true;
        dialog.FindFiles();
        Select(dialog, name: "keep.oasg");
        MessageDialog.ShowNotice(fixture.Message, "a notice");
        dialog.AskToDelete();
        dialog.AskToDelete();

        Assert.False(fixture.Message.YesNoPanel.Visible);
        Assert.Contains("a notice", fixture.Message.MessageMemo.Items.Text);
        Assert.True(File.Exists(host));

        fixture.Message.OKBtnClick();

        Assert.True(fixture.Message.YesNoPanel.Visible);
        Assert.Contains("keep.oasg", fixture.Message.MessageMemo.Items.Text);
        fixture.Message.YesBtnClick();
        Assert.False(File.Exists(host));
        Assert.False(fixture.Message.Window.Visible);
    }

    [Fact]
    public void AQuestionDroppedWithoutAnAnswerEndsTheDeleteState()
    {
        UseLayers();
        string host = WriteUser("keep.oasg");
        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;
        dialog.Window.Visible = true;
        dialog.FindFiles();
        Select(dialog, name: "keep.oasg");
        dialog.AskToDelete();
        Assert.True(DeleteKeyIsAttached(fixture.Message));

        dialog.ForgetWorld();
        fixture.Message.ForgetWorld();

        Assert.True(File.Exists(host));
        Assert.False(DeleteKeyIsAttached(fixture.Message));
        Assert.False(fixture.Message.Window.Visible);
        dialog.AskToDelete();
        Assert.True(fixture.Message.YesNoPanel.Visible);
        Assert.Contains("keep.oasg", fixture.Message.MessageMemo.Items.Text);
        fixture.Message.YesBtnClick();
        Assert.False(File.Exists(host));
        Assert.False(fixture.Message.Window.Visible);
    }

    [Fact]
    public void TheLoadWindowClearsTheNameOfTheLastSave()
    {
        UseLayers();
        string host = WriteUser("only.oasg");
        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;
        dialog.FindFiles();
        Select(dialog, name: "only.oasg");
        dialog.AskToDelete();
        fixture.Message.YesBtnClick();

        Assert.False(File.Exists(host));
        Assert.Equal(expected: -1, actual: dialog.FileList.Selected);
        Assert.Equal(expected: "", actual: dialog.SaveFileNameEdit.Text);
        Assert.Equal(expected: "", actual: dialog.FileNameEdit.Text);
    }

    [Fact]
    public void TheSaveWindowDropsTheRowNameAndKeepsATypedName()
    {
        UseLayers();
        string only = WriteUser("only.oasg");
        using DialogFixture fixture = new();
        FileDialogWindow dialog = fixture.Dialog;
        dialog.Mode = FileDialogMode.Save;
        dialog.FindFiles();
        Select(dialog, name: "only.oasg");
        dialog.AskToDelete();
        fixture.Message.YesBtnClick();

        Assert.False(File.Exists(only));
        Assert.Equal(expected: "", actual: dialog.SaveFileNameEdit.Text);
        Assert.Equal(expected: "", actual: dialog.FileNameEdit.Text);

        string kept = WriteUser("keep.oasg");
        dialog.FindFiles();
        Select(dialog, name: "keep.oasg");
        dialog.SaveFileNameEdit.Text = "typednew";
        dialog.AskToDelete();
        fixture.Message.YesBtnClick();

        Assert.False(File.Exists(kept));
        Assert.Equal(expected: "typednew", actual: dialog.SaveFileNameEdit.Text);
        Assert.Equal(expected: "typednew", actual: dialog.FileNameEdit.Text);
    }

    private void UseLayers()
    {
        RtlHost.Files = new LayeredFileSystem(Path.Combine(_directory, "root"), userDirectory: Path.Combine(_directory, "user"));
        Assert.True(RtlHost.Files.SetCurrentDirectory("Save"));
    }

    private string WriteUser(string name)
    {
        string path = Path.Combine(_directory, "user", "Save", name);
        File.WriteAllBytes(path, bytes: [1]);
        return path;
    }

    private void WriteRoot(string name)
    {
        string path = Path.Combine(_directory, "root", "Save", name);
        File.WriteAllBytes(path, bytes: [1]);
    }

    private static WindowManager Attach(FileDialogWindow dialog, MessageDialog message)
    {
        WindowManager manager = new(null);
        dialog.UI.General.Manager = manager;
        dialog.Window.SetOwner(manager);
        message.Window.SetOwner(manager);
        // The fixture builds the windows without the layout that writes these priorities.
        dialog.Window.Priority = 300;
        message.Window.Priority = 600;
        dialog.Window.Visible = true;
        return manager;
    }

    private static void Place(UIComponent component, int left, int top, int width, int height)
    {
        component.SetWinLeftWithoutInvalidate(left);
        component.SetWinTopWithoutInvalidate(top);
        component.SetWinWidthWithoutInvalidate(width);
        component.SetWinHeightWithoutInvalidate(height);
    }

    private static void Click(WindowManager manager, int x, int y)
    {
        manager.CheckMouseDown(MouseButton.Left, shift: ShiftStates.None, x, y);
        manager.CheckMouseUp(MouseButton.Left, shift: ShiftStates.None, x, y);
    }

    private static string RowText(FileDialogWindow dialog)
    {
        int selected = dialog.FileList.Selected;
        return (uint)selected < (uint)dialog.FileList.Items.Count ? dialog.FileList.Items[selected] : "";
    }

    private static bool DeleteKeyIsAttached(MessageDialog message)
    {
        FieldInfo? field = typeof(UIComponent).GetField("KeyPressed", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic);
        Delegate? handlers = (Delegate?)field?.GetValue(message.Window);
        return handlers?.GetInvocationList().Any(handler => handler.Method.Name == "DeleteQuestionKey") == true;
    }

    private static string GameName(string name)
    {
        string current = RtlHost.Files.CurrentDirectory;
        if (current.Length == 0 || current[^1] != '\\')
        {
            current += "\\";
        }

        return current + name;
    }

    private static void Select(FileDialogWindow dialog, string name)
    {
        int index = dialog.FileList.Items.IndexOf(name);
        Assert.True(index >= 0, userMessage: name);
        dialog.FileList.Selected = index;
        dialog.FileLBChange(dialog.FileList);
    }

    private static void AssertOn(FileDialogWindow dialog)
    {
        Assert.True(dialog.DeleteButton.CaptureInput);
        Assert.Equal(Color.Black, dialog.DeleteButton.TextColor);
        Assert.Equal(PortMessage.Translate(PortText.DeleteSave), dialog.DeleteButton.Text);
        Assert.True(dialog.DeleteButton.Visible);
    }

    private static void AssertOff(FileDialogWindow dialog)
    {
        Assert.False(dialog.DeleteButton.CaptureInput);
        Assert.Equal(new Color(72, 48, 24), dialog.DeleteButton.TextColor);
        Assert.Equal(PortMessage.Translate(PortText.DeleteSave), dialog.DeleteButton.Text);
        Assert.True(dialog.DeleteButton.Visible);
    }

    private static DirectoryNotFoundException SampleMissingFolder(string folder)
    {
        try
        {
            _ = Directory.GetFiles(folder);
        }
        catch (DirectoryNotFoundException error)
        {
            return error;
        }

        throw new InvalidOperationException("The folder is still there.");
    }

    private sealed class DialogFixture : IDisposable
    {
        private readonly Component _owner = new();
        private bool _destroyed;

        internal DialogFixture()
        {
            UIContext ui = new(EngineFixture.Engine);
            _ = ui.Add(new General(ui));
            Dialog = ui.Add(new FileDialogWindow(ui));
            Message = ui.Add(new MessageDialog(ui));
            DialogControls.Fill(Dialog, _owner);
            DialogControls.Fill(Message, _owner);
            typeof(FileDialogWindow).GetProperty(nameof(FileDialogWindow.Window))!.SetValue(Dialog, value: new Window(_owner));
            SetList(Dialog, name: "Drives", value: new DelphiStringList());
            SetList(Dialog, name: "Directories", value: new DelphiStringList());
            SetList(Dialog, name: "Files", value: new DelphiStringList<FileTime>());
            Dialog.Directory = RtlHost.Files.CurrentDirectory;
            Dialog.Mode = FileDialogMode.Load;
            Message.Window.Hidden += (_, _) => Message.DlgHide();
        }

        internal FileDialogWindow Dialog { get; }

        internal MessageDialog Message { get; }

        public void Dispose()
        {
            if (_destroyed)
            {
                return;
            }

            _destroyed = true;
            Dialog.FileDialogWindowDestroy();
            _ = typeof(FileDialogWindow).GetMethod("ReleaseAttempt", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(Dialog, parameters: null);
            Dialog.Dispose();
            Message.Dispose();
            _owner.Dispose();
        }

        private static void SetList(FileDialogWindow dialog, string name, object value)
        {
            PropertyInfo property = typeof(FileDialogWindow).GetProperty(name, bindingAttr: BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException($"The property {name} is missing.");
            property.SetValue(dialog, value);
        }
    }

    // Windows refuses a delete of a read-only file. Other hosts refuse it when the folder cannot be written.
    // Effective is false when the host ignores that, as a root account does.
    private sealed class RefusedFile : IDisposable
    {
        private readonly string _file;
        private readonly string _folder;
        private readonly UnixFileMode _folderMode;
        private Exception? _reason;

        internal RefusedFile(string file)
        {
            _file = file;
            _folder = Path.GetDirectoryName(file)!;
            if (OperatingSystem.IsWindows())
            {
                File.SetAttributes(file, fileAttributes: FileAttributes.ReadOnly);
                Effective = true;
                Reason = Probe();
                return;
            }

            _folderMode = File.GetUnixFileMode(_folder);
            File.SetUnixFileMode(_folder, mode: UnixFileMode.UserRead | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
            string probe = Path.Combine(_folder, "probe.tmp");
            try
            {
                File.WriteAllBytes(probe, bytes: []);
                File.Delete(probe);
                Effective = false;
                Reason = "";
            }
            catch (UnauthorizedAccessException)
            {
                Effective = true;
                Reason = Probe();
            }
        }

        internal bool Effective { get; }

        internal string Reason { get; }

        public void Dispose()
        {
            if (OperatingSystem.IsWindows())
            {
                File.SetAttributes(_file, fileAttributes: FileAttributes.Normal);
                return;
            }

            File.SetUnixFileMode(_folder, mode: _folderMode);
        }

        private string Probe()
        {
            try
            {
                File.Delete(_file);
                File.WriteAllBytes(_file, bytes: [1]);
                if (OperatingSystem.IsWindows())
                {
                    File.SetAttributes(_file, fileAttributes: FileAttributes.ReadOnly);
                }

                _reason = new IOException("The host deleted the file.");
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                _reason = error;
            }

            return PlayerFiles.Reason(_reason);
        }
    }

    private sealed class CompanionStays(IFileSystem inner, string companion) : DelegatingFileSystem(inner)
    {
        public override void DeleteOwnCopy(string path)
        {
            if (PhysicalFileSystem.SamePath(Inner, first: path, second: companion))
            {
                throw new UnauthorizedAccessException(path);
            }

            base.DeleteOwnCopy(path);
        }
    }

    private sealed class OtherFolder(IFileSystem inner, string folder) : DelegatingFileSystem(inner)
    {
        public override string? SaveFolder => folder;
    }

    private sealed class GoneAtDelete(IFileSystem inner, string host) : DelegatingFileSystem(inner)
    {
        public override void DeleteOwnCopy(string path)
        {
            if (File.Exists(host))
            {
                File.Delete(host);
            }

            throw new FileNotFoundException(path);
        }
    }

    private sealed class ThrowsOnDelete(IFileSystem inner, string message) : DelegatingFileSystem(inner)
    {
        public override void DeleteOwnCopy(string path) => throw new DirectoryNotFoundException(message);
    }
}
