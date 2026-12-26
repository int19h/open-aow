using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Windows;
using Aow.Game.World.Map;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

// Issue 700. A message whose sender has left the game offers no reply, and Cancel closes the window.
public sealed class DiplomacySender700Tests(ITestOutputHelper output)
{
    private const string CaseVariable = "AOW_DIPLOMACY700_CASE";

    [InstalledCreateFact]
    public Task AMessageFromAPlayerWhoLeftOffersNoReply() => RunAlone(PlayTurn);

    [InstalledCreateFact]
    public Task ASenderWhoFallsWhileTheMessageIsOpenLosesTheReply() => RunAlone(PlayWhileOpen);

    [InstalledCreateFact]
    public Task TheEmulatedWindowKeepsTheReplyOfAPlayerWhoLeft() => RunAlone(PlayEmulated);

    private static void PlayTurn(MainForm form, StringBuilder report)
    {
        RelationWindow window = form.UI.RelationWindow;
        Player sender = Sender(form);
        sender.Status = PlayerStatus.Terminated;
        ShowMessage(form, sender: sender);
        Button reply = NamedButton(window.ReceivedMessagePanel, name: "RMReplyBtn");
        _ = report.AppendLine($"turn reply={reply.Visible} window={window.MainWindow.Visible}");
        Assert.True(window.ReceivedMessagePanel.Visible);
        Assert.True(window.MainWindow.Visible);
        Assert.False(reply.Visible);
        window.RMCancelBtnClick();
        Assert.False(window.MainWindow.Visible);
    }

    private static void PlayWhileOpen(MainForm form, StringBuilder report)
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        typeof(StrategicMap).GetProperty(nameof(StrategicMap.PlayMode))!.SetValue(map, value: PlayMode.Simultaneous);
        RelationWindow window = form.UI.RelationWindow;
        Player sender = Sender(form);
        ShowMessage(form, sender: sender);
        Button reply = NamedButton(window.ReceivedMessagePanel, name: "RMReplyBtn");
        Assert.True(reply.Visible);
        sender.Status = PlayerStatus.Terminated;
        Run(form, count: 5);
        _ = report.AppendLine($"open reply={reply.Visible} window={window.MainWindow.Visible}");
        Assert.True(window.MainWindow.Visible);
        Assert.True(window.ReceivedMessagePanel.Visible);
        Assert.False(reply.Visible);
        window.RMCancelBtnClick();
        Assert.False(window.MainWindow.Visible);
    }

    private static void PlayEmulated(MainForm form, StringBuilder report)
    {
        Environment.SetEnvironmentVariable(GateSwitches.EmulateOriginalBugsVariable, value: "1");
        GateSwitches.Enter(nameof(DiplomacySender700Tests), arguments: []);
        RelationWindow window = form.UI.RelationWindow;
        Player sender = Sender(form);
        sender.Status = PlayerStatus.Terminated;
        ShowMessage(form, sender: sender);
        Button reply = NamedButton(window.ReceivedMessagePanel, name: "RMReplyBtn");
        _ = report.AppendLine($"emulated reply={reply.Visible} window={window.MainWindow.Visible}");
        Assert.True(reply.Visible);
        window.RMCancelBtnClick();
        Assert.True(window.MainWindow.Visible);
    }

    private static void ShowMessage(MainForm form, Player sender)
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        PlayerId human = map.SeatedPlayer!.Value;
        DiplomaticAction action = new(null)
        {
            Holder = map,
            Source = sender.PlayerIndex,
            Target = human,
            Day = map.Day,
            Proposal = new SendMessage { Message = ["The border is quiet."] },
        };
        RelationWindow.ShowDiplomaticEvent(form.UI.RelationWindow, eventValue: action.CreateEventLog(), done: null);
    }

    private static Player Sender(MainForm form)
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        PlayerId id = Enumerable.Range(1, count: map.Players.Count - 1)
            .Select(static index => PlayerId.FromInt32(index))
            .First(player => map.Players.GetPlayers(player).PlayerType is not (PlayerType.Human or PlayerType.Independent or PlayerType.Free)
                && map.Players.GetPlayers(player).Status == PlayerStatus.Playing);
        return map.Players.GetPlayers(id);
    }

    private static Button NamedButton(Panel panel, string name)
    {
        for (int i = 0; i < panel.Children.Count; i++)
        {
            if (panel.Children[i] is Button button && button.Name == name)
            {
                return button;
            }
        }

        throw new InvalidOperationException($"The panel has no {name}.");
    }

    private static void Run(MainForm form, int count)
    {
        for (int i = 0; i < count; i++)
        {
            form.Run((int)form.Display.PresentedFrames + 1);
        }
    }

    private async Task RunAlone(Action<MainForm, StringBuilder> play, [CallerMemberName] string name = "")
    {
        if (Environment.GetEnvironmentVariable(CaseVariable) == name)
        {
            Play(play);
            return;
        }

        ProcessStartInfo start = new("dotnet") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("vstest");
        start.ArgumentList.Add(typeof(DiplomacySender700Tests).Assembly.Location);
        start.ArgumentList.Add($"/TestCaseFilter:FullyQualifiedName~{nameof(DiplomacySender700Tests)}.{name}");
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
        output.WriteLine(log);
        Assert.True(process.ExitCode == 0, userMessage: log);
    }

    private static void Play(Action<MainForm, StringBuilder> play)
    {
        DirectoryInfo user = Directory.CreateTempSubdirectory("openaow-o700-");
        StringBuilder report = new();
        try
        {
            LayeredFileSystem files = new(InstalledSave.Root, userDirectory: user.FullName);
            RtlHost.InstallHost(new QuietHost(InstalledSave.Root, files));
            HeadlessDisplayHost display = new(user.FullName, width: 640, height: 480) { CaptureWhen = static () => false };
            using MainForm form = MainForm.Create(display, argument: InstalledSave.Stage(user.FullName), mute: true, audioOutput: false);
            LegacyApplication.MessageHandler = text => report.AppendLine($"message: {text}");
            Run(form, count: 10);
            form.UI.Engine.Hooks.SuppressAI = true;
            form.UI.NewTurnDialog.Window.Visible = false;
            Run(form, count: 5);
            play(form, report);
        }
        finally
        {
            Console.WriteLine(report);
            user.Delete(recursive: true);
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
