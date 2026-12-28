using Aow.Game.Session;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 714. A waiting save event takes the chosen name, and its own callback writes the file.
/// A running campaign does not take that write. The e-mail turn and the lost connection are the
/// other callers. A lost connection leaves the game on a cancel. An e-mail turn does not.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class Issue714SaveEventCallerTests
{
    [Fact]
    public void EmailEndTurnSaveWritesTheChosenScenarioName()
    {
        using ExitWindowRun run = OpenEmail();
        run.Map.PlayerControl.EndTurn(PlayerId.Player1);

        Assert.True(run.SaveWindowVisible, userMessage: "the e-mail end of turn did not open the save window");
        run.SaveAs("kept");

        Player player = run.Map.Players.GetPlayers(PlayerId.Player1);
        Assert.True(player.PbemSettings.Status.Contains(PbemPlayerStatuses.TurnDone));
        Assert.False(player.PbemSettings.Status.Contains(PbemPlayerStatuses.Playing));
        Assert.True(File.Exists(EmailFile(run, name: "kept.asg")), userMessage: string.Join(separator: " | ", values: run.Warnings));
        Assert.False(File.Exists(RtlHost.Files.HostPath("story.ocam")));
    }

    [Fact]
    public void EmailEndTurnSaveFailureKeepsTheTurn()
    {
        using ExitWindowRun run = OpenEmail();
        run.Map.PlayerControl.EndTurn(PlayerId.Player1);
        RefuseCreate(action: () => run.SaveAs("kept"));

        Player player = run.Map.Players.GetPlayers(PlayerId.Player1);
        Assert.True(player.PbemSettings.Status.Contains(PbemPlayerStatuses.Playing));
        Assert.False(player.PbemSettings.Status.Contains(PbemPlayerStatuses.TurnDone));
        Assert.Contains("Could not save", string.Join(separator: "\n", values: run.Warnings), comparisonType: StringComparison.Ordinal);
        Assert.False(File.Exists(EmailFile(run, name: "kept.asg")));
    }

    [Fact]
    public void EmailEndTurnSaveCancelKeepsTheTurn()
    {
        using ExitWindowRun run = OpenEmail();
        run.Map.PlayerControl.EndTurn(PlayerId.Player1);
        run.CloseSave();

        Player player = run.Map.Players.GetPlayers(PlayerId.Player1);
        Assert.True(player.PbemSettings.Status.Contains(PbemPlayerStatuses.Playing));
        Assert.False(run.Map.ExitPending);
        Assert.False(File.Exists(EmailFile(run, name: "kept.asg")));
    }

    [Fact]
    public void EmailExitSaveWritesTheChosenScenarioNameAndLeaves()
    {
        using ExitWindowRun run = OpenEmail();
        run.Map.PlayerControl.ExitGame(ExitGameMode.Exit, done: null);

        Assert.True(run.SaveWindowVisible, userMessage: "the e-mail exit did not open the save window");
        run.SaveAs("kept");

        Assert.True(run.Map.ExitPending, userMessage: string.Join(separator: " | ", values: run.Warnings));
        Assert.True(File.Exists(EmailFile(run, name: "kept.asg")));
        Assert.False(File.Exists(RtlHost.Files.HostPath("story.ocam")));
    }

    [Fact]
    public void EmailExitSaveFailureStaysInTheGame()
    {
        using ExitWindowRun run = OpenEmail();
        run.Map.PlayerControl.ExitGame(ExitGameMode.Exit, done: null);
        RefuseCreate(action: () => run.SaveAs("kept"));

        Assert.False(run.Map.ExitPending);
        Assert.Contains("Could not save", string.Join(separator: "\n", values: run.Warnings), comparisonType: StringComparison.Ordinal);
    }

    [Fact]
    public void EmailExitSaveCancelStaysInTheGame()
    {
        using ExitWindowRun run = OpenEmail();
        run.Map.PlayerControl.ExitGame(ExitGameMode.Exit, done: null);
        run.CloseSave();

        Assert.False(run.Map.ExitPending);
        Assert.False(run.SaveWindowVisible);
    }

    [Fact]
    public void ConnectionSaveWritesTheChosenNameAndLeaves()
    {
        using ExitWindowRun run = OpenConnection();
        run.Map.PlayerControl.ConnectionLost();
        run.Yes();
        run.NextFrames(2);

        Assert.True(run.SaveWindowVisible, userMessage: "the lost connection did not open the save window");
        run.SaveAs("kept");

        Assert.True(run.Map.ExitPending, userMessage: string.Join(separator: " | ", values: run.Warnings));
        Assert.True(File.Exists(RtlHost.Files.HostPath("kept.oacg")));
        Assert.False(File.Exists(RtlHost.Files.HostPath("story.ocam")));
    }

    [Fact]
    public void ConnectionSaveFailureStaysInTheGame()
    {
        using ExitWindowRun run = OpenConnection();
        run.Map.PlayerControl.ConnectionLost();
        run.Yes();
        run.NextFrames(2);
        RefuseCreate(action: () => run.SaveAs("kept"));

        Assert.False(run.Map.ExitPending);
        Assert.Contains("Could not save", string.Join(separator: "\n", values: run.Warnings), comparisonType: StringComparison.Ordinal);
    }

    [Fact]
    public void ConnectionSaveCancelLeavesTheGame()
    {
        using ExitWindowRun run = OpenConnection();
        run.Map.PlayerControl.ConnectionLost();
        run.Yes();
        run.NextFrames(2);
        run.CloseSave();

        Assert.True(run.Map.ExitPending, userMessage: "closing the connection save left the game open");
        Assert.False(File.Exists(RtlHost.Files.HostPath("kept.oacg")));
    }

    [Fact]
    public void ConnectionQuestionNoLeavesTheGame()
    {
        using ExitWindowRun run = OpenConnection();
        run.Map.PlayerControl.ConnectionLost();
        run.No();

        Assert.True(run.Map.ExitPending);
        Assert.False(run.SaveWindowVisible);
    }

    private static ExitWindowRun OpenEmail()
    {
        ExitWindowRun run = ExitWindowRun.OpenPlayable();
        run.Map.FileName = "Valley.hsm";
        run.UseCampaign("story.cam");
        run.UseEmailTurn();
        Player player = run.Map.Players.GetPlayers(PlayerId.Player1);
        player.Status = PlayerStatus.Playing;
        player.PlayerType = PlayerType.Human;
        player.PbemSettings.Status = PbemPlayerStatuses.Playing;
        player.PbemSettings.EmailGame.Name = "Autumn";
        run.Map.CurrentPlayer = PlayerId.Player1;
        // The player who is still playing is the next turn, so ending this turn does not start a day.
        Player next = run.Map.Players.GetPlayers(0);
        next.Status = PlayerStatus.Playing;
        next.PlayerType = PlayerType.Cpu1;
        run.Map.TurnOrder.Add(PlayerId.Player1);
        run.Map.TurnOrder.Add(PlayerId.Independent);
        return run;
    }

    private static ExitWindowRun OpenConnection()
    {
        ExitWindowRun run = ExitWindowRun.OpenPlayable();
        run.Map.FileName = "scenario.csm";
        run.UseCampaign("story.cam");
        return run;
    }

    private static string EmailFile(ExitWindowRun run, string name)
        => Path.Combine(Path.GetDirectoryName(run.SaveDirectory)!, "EmailIn", name);

    private static void RefuseCreate(Action action)
    {
        IFileSystem previousFiles = RtlHost.Files;
        RtlHost.Files = new ThrowingCreateFiles(previousFiles);
        try
        {
            action();
        }
        finally
        {
            RtlHost.Files = previousFiles;
        }
    }

    private sealed class ThrowingCreateFiles(IFileSystem inner) : DelegatingFileSystem(inner)
    {
        public override Stream Open(string path, FileOpenMode mode) => mode == FileOpenMode.Create
            ? throw new IOException("The test refuses the save write.")
            : Inner.Open(path, mode);
    }
}
