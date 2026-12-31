using System.Diagnostics;
using System.Reflection;
using Aow.Formats;
using Aow.Game.Events;
using Aow.Game.Host;
using Aow.Game.Session;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Platform;

namespace Aow.Game.Tests;

/// <summary>
/// Fold 1 of issue 714. A second exit while the save question is open, and an e-mail exit that
/// drops the continuation. The question, the save window and the next open are the real ones.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class Issue714Fold1Tests
{
    [Fact]
    public void ASecondExitWhileTheQuestionIsOpenIsRefused()
    {
        using ExitWindowRun run = ExitWindowRun.OpenPlayable();
        run.Map.FileName = "valley.hsm";
        run.Map.SetModified();
        List<bool> first = [];
        List<bool> second = [];
        run.Map.ExitGame(ExitGameMode.Exit, (_, exited) => first.Add(exited));

        Assert.Contains("Do you want to save this game?", run.Prompt, comparisonType: StringComparison.Ordinal);
        run.Map.ExitGame(ExitGameMode.Load, (_, exited) => second.Add(exited));

        Assert.Empty(first);
        Assert.Equal([false], second);
        Assert.Contains("Do you want to save this game?", run.Prompt, comparisonType: StringComparison.Ordinal);
        run.CancelQuestion();

        Assert.Equal([false], first);
        Assert.Equal([false], second);
        Assert.False(run.Map.ExitPending);
    }

    [Fact]
    public void ACloseWhileTheQuestionIsOpenSavesAndThenCloses()
    {
        using DialogReviewFold3Tests.RunningGame game = DialogReviewFold3Tests.RunningGame.Open();
        _ = game.InstallScenario("live.oasg", day: 4);
        _ = game.WriteSave("chosen.oasg", day: 9);
        game.ArmDialogs();
        StrategicMap map = game.Engine.StrategicMap ?? throw new InvalidOperationException("The running map is missing.");
        map.FileName = "valley.hsm";
        map.SetModified();
        bool closed = false;
        game.AskByLoading("chosen.oasg");

        Assert.Contains("Do you want to save this game?", game.Message.MessageMemo.Items.Text, comparisonType: StringComparison.Ordinal);
        // The load click stored ExitForLoad. The window close is the newer request.
        map.PlayerControl.ExitGame(ExitGameMode.Terminate, (_, exited) => closed |= exited);

        Assert.Contains("Do you want to save this game?", game.Message.MessageMemo.Items.Text, comparisonType: StringComparison.Ordinal);
        Assert.False(game.FileDialog.Window.Visible);
        game.Message.YesBtnClick();
        game.NextFrames(2);
        Assert.True(game.FileDialog.Window.Visible, userMessage: "the close did not keep a save window");
        game.FileDialog.SaveFileNameEdit.Text = "other";
        game.FileDialog.OpenbutClick();

        Assert.True(
            closed && GameHost.DeferredSetupAction == DeferredSetupAction.None,
            userMessage: $"closed={closed} deferred={GameHost.DeferredSetupAction} last={game.FileDialog.LastFileName} day={game.Engine.StrategicMap?.Day}");
        Assert.True(File.Exists(Path.Combine(game.SaveDirectory, "other.oasg")));
        Assert.Equal(expected: 4, actual: game.Engine.StrategicMap?.Day);
    }

    [Fact]
    public void AnEmailLoadOpensTheChosenGameAfterTheSave()
    {
        using DialogReviewFold3Tests.RunningGame game = OpenEmail(day: 4);
        _ = game.WriteSave("chosen.oasg", day: 9);
        game.AskByLoading("chosen.oasg");

        Assert.True(game.FileDialog.Window.Visible, userMessage: "the e-mail load did not open the save window");
        game.FileDialog.SaveFileNameEdit.Text = "kept";
        game.FileDialog.OpenbutClick();

        Assert.Equal(expected: DeferredSetupAction.OpenSelectedGame, actual: GameHost.DeferredSetupAction);
        Assert.True(EmailFileExists(game, name: "kept.asg"), userMessage: "the e-mail save was not written");
        game.OpenDeferredGame();

        int? day = game.Engine.StrategicMap?.Day;
        Assert.True(day == 9, userMessage: $"day={day} file={game.Engine.StrategicMap?.FileName} last={game.FileDialog.LastFileName}");
    }

    [Fact]
    public void AnEmailQuitRunsTheCloseAfterTheSave()
    {
        using DialogReviewFold3Tests.RunningGame game = OpenEmail(day: 4);
        bool closed = false;
        StrategicMap map = game.Engine.StrategicMap ?? throw new InvalidOperationException("The running map is missing.");
        map.ExitGame(ExitGameMode.Terminate, (_, exited) => closed |= exited);

        Assert.True(game.FileDialog.Window.Visible, userMessage: "the e-mail quit did not open the save window");
        Assert.False(closed);
        game.FileDialog.SaveFileNameEdit.Text = "kept";
        game.FileDialog.OpenbutClick();

        Assert.True(closed, userMessage: $"closed={closed} exit={game.Engine.StrategicMap?.ExitPending}");
        Assert.True(EmailFileExists(game, name: "kept.asg"));
        Assert.True(game.Engine.StrategicMap?.ExitPending);
    }

    private static DialogReviewFold3Tests.RunningGame OpenEmail(int day)
    {
        DialogReviewFold3Tests.RunningGame game = DialogReviewFold3Tests.RunningGame.Open();
        try
        {
            _ = game.InstallScenario("live.oasg", day: day);
            game.ArmDialogs();
            StrategicMap map = game.Engine.StrategicMap ?? throw new InvalidOperationException("The running map is missing.");
            // The e-mail directory is the startup folder. The host writes that folder with Delphi separators.
            string root = game.User.Replace(Path.AltDirectorySeparatorChar, '\\').Replace(Path.DirectorySeparatorChar, '\\');
            game.Engine.StartupDirectory = root.EndsWith('\\') ? root : root + "\\";
            _ = Directory.CreateDirectory(Path.Combine(game.User, "EmailIn"));
            map.FileName = "Valley.hsm";
            map.ConnectionType = PlayerConnectionType.Email;
            map.SetupPlayerControl(PlayMode.Turn, connection: PlayerConnectionType.Email);
            Player player = map.Players[PlayerId.Player1];
            player.Status = PlayerStatus.Playing;
            player.PlayerType = PlayerType.Human;
            player.PbemSettings.Status = PbemPlayerStatuses.Playing;
            player.PbemSettings.EmailGame.Name = "Autumn";
            map.CurrentPlayer = PlayerId.Player1;
            map.SetModified();
            return game;
        }
        catch
        {
            game.Dispose();
            throw;
        }
    }

    private static bool EmailFileExists(DialogReviewFold3Tests.RunningGame game, string name)
        => File.Exists(Path.Combine(game.User, "EmailIn", name));
}

/// <summary>
/// The same two requests through <see cref="MainForm.CloseRequested"/> and the file dialog of a running game.
/// </summary>
public sealed class Issue714Fold1WindowTests
{
    private const string CaseVariable = "AOW_G714_FOLD";

    [InstalledCreateFact]
    public Task ACloseDuringALoadSavesAndClosesTheApplication() => RunAlone(CloseDuringLoad);

    [InstalledCreateFact]
    public Task AnEmailQuitFromTheWindowCloseSavesAndCloses() => RunAlone(EmailQuit);

    [InstalledCreateFact]
    public Task AMenuExitThenAWindowCloseAsksOnceSavesAndCloses() => RunAlone(MenuExitThenClose);

    [InstalledCreateFact]
    public Task AnEmailMenuExitThenAWindowCloseSavesOnceAndCloses() => RunAlone(EmailMenuExitThenClose);

    private static void CloseDuringLoad(MainForm form, string user)
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        string savedName = map.MapName;
        string saveDirectory = Path.Combine(user, "Save");
        form.UI.Engine.SaveHsm(Path.Combine(saveDirectory, "chosen.oasg"), progress: null, profile: GameProfile.WorldMap);
        map.FileName = "valley.hsm";
        map.MapName = "CHANGED";
        map.SetModified();
        Assert.True(RtlHost.Files.SetCurrentDirectory(saveDirectory));
        FileDialogWindow dialog = form.UI.FileDialogWindow;
        dialog.Mode = FileDialogMode.Load;
        dialog.SaveFileNameEdit.Text = "chosen.oasg";
        dialog.OpenbutClick();

        Assert.Contains("Do you want to save this game?", form.UI.MessageDialog.MessageMemo.Items.Text, comparisonType: StringComparison.Ordinal);
        Assert.False(form.CloseRequested());
        Assert.Contains("Do you want to save this game?", form.UI.MessageDialog.MessageMemo.Items.Text, comparisonType: StringComparison.Ordinal);
        Assert.False(form.IsClosed);
        form.UI.MessageDialog.YesBtnClick();
        Run(form, count: 3);
        Assert.True(dialog.Window.Visible, userMessage: "Yes did not open the save window");
        dialog.SaveFileNameEdit.Text = "other";
        dialog.OpenbutClick();

        Assert.True(
            form.IsClosed && GameHost.DeferredSetupAction == DeferredSetupAction.None && map.MapName == "CHANGED",
            userMessage: $"closed={form.IsClosed} deferred={GameHost.DeferredSetupAction} name={form.UI.Engine.StrategicMapOrNull?.MapName} saved={savedName} last={dialog.LastFileName}");
        Assert.True(File.Exists(Path.Combine(saveDirectory, "other.oasg")));
    }

    private static void EmailQuit(MainForm form, string user)
    {
        PrepareEmail(form, user: user);
        Assert.False(form.CloseRequested());
        FileDialogWindow dialog = form.UI.FileDialogWindow;
        Assert.True(dialog.Window.Visible, userMessage: "the window close did not open the e-mail save");
        Assert.False(form.IsClosed);
        dialog.SaveFileNameEdit.Text = "kept";
        dialog.OpenbutClick();

        Assert.True(form.IsClosed, userMessage: $"closed={form.IsClosed} exit={form.UI.Engine.StrategicMapOrNull?.ExitPending}");
        Assert.True(File.Exists(Path.Combine(user, "EmailIn", "kept.asg")));
    }

    private static void MenuExitThenClose(MainForm form, string user)
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        map.FileName = "valley.hsm";
        map.SetModified();
        PickExitToTitle(form);
        Run(form, count: 5);
        string question = form.UI.MessageDialog.MessageMemo.Items.Text;
        Assert.Contains("Do you want to save this game?", question, comparisonType: StringComparison.Ordinal);
        int queued = QueuedLogs(map);
        Assert.False(form.CloseRequested());
        Assert.Equal(expected: queued, actual: QueuedLogs(map));
        Assert.Equal(expected: question, actual: form.UI.MessageDialog.MessageMemo.Items.Text);
        Assert.False(form.IsClosed);
        form.UI.MessageDialog.YesBtnClick();
        Run(form, count: 3);
        FileDialogWindow dialog = form.UI.FileDialogWindow;
        Assert.True(dialog.Window.Visible, userMessage: "Yes did not open the save window");
        dialog.SaveFileNameEdit.Text = "other";
        dialog.OpenbutClick();
        Run(form, count: 5);

        Assert.True(
            form.IsClosed && !form.UI.MessageDialog.Window.Visible && File.Exists(Path.Combine(user, "Save", "other.oasg")),
            userMessage: $"closed={form.IsClosed} message={form.UI.MessageDialog.Window.Visible} queued={QueuedLogs(map)}");
    }

    private static void EmailMenuExitThenClose(MainForm form, string user)
    {
        PrepareEmail(form, user: user);
        StrategicMap map = form.UI.Engine.StrategicMap;
        PickExitToTitle(form);
        Run(form, count: 5);
        FileDialogWindow dialog = form.UI.FileDialogWindow;
        Assert.True(dialog.Window.Visible, userMessage: "the menu exit did not open the e-mail save");
        int queued = QueuedLogs(map);
        Assert.False(form.CloseRequested());
        Assert.Equal(expected: queued, actual: QueuedLogs(map));
        Assert.True(dialog.Window.Visible, userMessage: "the close replaced the e-mail save window");
        Assert.False(form.IsClosed);
        dialog.SaveFileNameEdit.Text = "kept";
        dialog.OpenbutClick();
        Run(form, count: 5);

        Assert.True(
            form.IsClosed && !dialog.Window.Visible && File.Exists(Path.Combine(user, "EmailIn", "kept.asg")),
            userMessage: $"closed={form.IsClosed} save={dialog.Window.Visible} queued={QueuedLogs(map)}");
    }

    private static void PickExitToTitle(MainForm form)
    {
        Menu endMenu = form.UI.General.Manager.Children.OfType<Menu>().Single(menu => menu.Name == "EndMenu");
        endMenu.SelectedItem = 1;
        form.UI.PopupWindows.EndMenuSelect(endMenu);
    }

    private static int QueuedLogs(StrategicMap map)
    {
        FieldInfo field = typeof(StrategicMap).GetField(name: "_executeEventLogCallBacks", bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("The event queue is missing.");
        ExecuteEventLogCallbackList list = (ExecuteEventLogCallbackList)field.GetValue(map)!;
        return list.Count;
    }

    private static void PrepareEmail(MainForm form, string user)
    {
        string root = user.Replace(Path.AltDirectorySeparatorChar, '\\').Replace(Path.DirectorySeparatorChar, '\\');
        form.UI.Engine.StartupDirectory = root.EndsWith('\\') ? root : root + "\\";
        _ = Directory.CreateDirectory(Path.Combine(user, "EmailIn"));
        _ = Directory.CreateDirectory(Path.Combine(user, "Save"));
        StrategicMap map = form.UI.Engine.StrategicMap;
        map.FileName = "Valley.hsm";
        map.ConnectionType = PlayerConnectionType.Email;
        map.SetupPlayerControl(PlayMode.Turn, connection: PlayerConnectionType.Email);
        PlayerId current = map.SeatedPlayer ?? PlayerId.Player1;
        Player player = map.Players[current];
        player.Status = PlayerStatus.Playing;
        player.PlayerType = PlayerType.Human;
        player.PbemSettings.Status = PbemPlayerStatuses.Playing;
        player.PbemSettings.EmailGame.Name = "Autumn";
        map.CurrentPlayer = current;
        map.SetModified();
    }

    private async Task RunAlone(Action<MainForm, string> play, [System.Runtime.CompilerServices.CallerMemberName] string name = "")
    {
        if (Environment.GetEnvironmentVariable(CaseVariable) == name)
        {
            Play(play);
            return;
        }

        ProcessStartInfo start = new("dotnet") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("vstest");
        start.ArgumentList.Add(typeof(Issue714Fold1WindowTests).Assembly.Location);
        start.ArgumentList.Add($"/TestCaseFilter:FullyQualifiedName~{nameof(Issue714Fold1WindowTests)}.{name}");
        start.ArgumentList.Add("/logger:console;verbosity=detailed");
        start.Environment[CaseVariable] = name;
        using Process process = Process.Start(start)!;
        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
        Task<string> stderr = process.StandardError.ReadToEndAsync();
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(240));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }

        string log = await stdout + await stderr;
        Assert.True(process.ExitCode == 0, userMessage: log);
    }

    private static void Play(Action<MainForm, string> play)
    {
        DirectoryInfo user = Directory.CreateTempSubdirectory("openaow-g714-");
        try
        {
            LayeredFileSystem files = new(InstalledSave.Root, userDirectory: user.FullName);
            RtlHost.InstallHost(new QuietHost(InstalledSave.Root, files));
            HeadlessDisplayHost display = new(user.FullName, width: 640, height: 480) { CaptureWhen = static () => false };
            using MainForm form = MainForm.Create(display, argument: InstalledSave.Stage(user.FullName), mute: true, audioOutput: false);
            Run(form, count: 10);
            form.UI.Engine.Hooks.SuppressAI = true;
            form.UI.NewTurnDialog.Window.Visible = false;
            Run(form, count: 5);
            Assert.NotNull(form.UI.Engine.StrategicMapOrNull);
            play(form, user.FullName);
        }
        finally
        {
            user.Delete(recursive: true);
        }
    }

    private static void Run(MainForm form, int count)
    {
        for (int i = 0; i < count; i++)
        {
            form.Run((int)form.Display.PresentedFrames + 1);
        }
    }

    private sealed class QuietHost(string gameRoot, LayeredFileSystem files) : IRtlHost, IDialogService, IClock
    {
        public IFileSystem Files => files;
        public IDialogService Dialogs => this;
        public IClock Clock => this;
        public ISettingsStore Settings { get; } = Quiet();
        public string ExecutableName { get; } = files.ExpandPath(Path.Combine(gameRoot, "AoW.exe"));
        public string GameRoot { get; } = gameRoot;
        public DateTime Now => new(year: 2020, month: 1, day: 2, hour: 3, minute: 4, second: 5, kind: DateTimeKind.Utc);
        public uint TickCount => 0;
        public double ElapsedMilliseconds => 0;

        public void WaitMilliseconds(int milliseconds) => ArgumentOutOfRangeException.ThrowIfNegative(milliseconds);
        public int Show(DialogRequest request) => request.DefaultResult;

        private static MemorySettingsStore Quiet()
        {
            MemorySettingsStore settings = new();
            settings.Write(@"\Software\Triumph Studios\Age of Wonders\General\Skip Intro", value: true);
            settings.Write(@"\Software\Triumph Studios\Age of Wonders\Sound\Music Enabled", value: false);
            settings.Write(@"\Software\Triumph Studios\Age of Wonders\Sound\Sound Effects Enabled", value: false);
            return settings;
        }
    }
}
