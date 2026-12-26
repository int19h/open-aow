using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.World.Map;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 716. The automatic save of a won campaign scenario is optional. A failed write is reported
/// the way a turn autosave reports it, and the results event and the other player's loss still run.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class Issue716VictorySaveTests
{
    [Theory]
    [InlineData(PlayMode.Turn)]
    [InlineData(PlayMode.Simultaneous)]
    public void AFailedVictorySaveStillShowsTheResults(PlayMode mode)
    {
        using ExitWindowRun run = ExitWindowRun.OpenPlayable();
        typeof(StrategicMap).GetProperty(nameof(StrategicMap.GameType))!.SetValue(run.Map, value: GameType.Campaign);
        run.UseCampaign("story.cam");
        run.Map.MapName = "Valley";
        run.Map.AlliedVictory = false;
        run.Map.Players.SetNumberOfPlayers(2);
        Player independent = run.Map.Players.GetPlayers(PlayerId.Independent);
        Player winner = run.Map.Players.GetPlayers(PlayerId.Player1);
        Player other = run.Map.Players.GetPlayers(PlayerId.Player2);
        independent.PlayerType = PlayerType.Independent;
        independent.Status = PlayerStatus.Idle;
        winner.PlayerType = PlayerType.Human;
        winner.Status = PlayerStatus.Playing;
        winner.SetLeader(new Leader(null) { Holder = EngineFixture.Engine, HeroName = "Amy" });
        other.PlayerType = PlayerType.Cpu1;
        other.Status = PlayerStatus.Playing;
        // The map opened with two players, and its communication list matches that count. The added
        // player gets settings when the control is built again, after the types are set.
        _ = run.Map.PlayerCommunicator.ActivatePlayerCommunicationControl(null!);
        run.Map.SetupPlayerControl(mode, connection: PlayerConnectionType.Local);
        run.Map.TokenManager.CreatePlayer(PlayerId.Independent);
        run.Map.TokenManager.CreatePlayer(PlayerId.Player1);
        run.Map.TokenManager.CreatePlayer(PlayerId.Player2);
        // The turn control ends the turn of the player who is current. Neither the winner nor the
        // loser is current, so that step stays out of the victory.
        run.Map.CurrentPlayer = PlayerId.Independent;
        // The turn control's seat change redraws the map. This map has no surface, so the seat is stored directly.
        run.Map.SeatedPlayer = PlayerId.Player1;
        List<GameOverEventLog> results = [];
        run.Map.ExecutingEventLog += (_, args) =>
        {
            if (args.Info.Log is GameOverEventLog log)
            {
                results.Add(log);
            }
        };

        // Retrieve removes the handicap abilities. A pack that has them lets the write be the step that fails.
        GamePack pack = new(null, holder: EngineFixture.Engine);
        try
        {
            using IDisposable packScope = EngineFixture.UsePack(pack);
            _ = packScope;
            pack.AbilityControl.RegisterAbility(AbilityRules.CreateEnhancementAbility(AbilityId.Cursed, name: "Cursed", selectionTypes: AbilitySelectionTypes.None, engine: EngineFixture.Engine));
            pack.AbilityControl.RegisterAbility(AbilityRules.CreateEnhancementAbility(AbilityId.Vertigo, name: "Vertigo", selectionTypes: AbilitySelectionTypes.None, engine: EngineFixture.Engine));
            pack.AbilityControl.RegisterAbility(AbilityRules.CreateEnhancementAbility(AbilityId.HolyFear, name: "HolyFear", selectionTypes: AbilitySelectionTypes.None, engine: EngineFixture.Engine));
            IFileSystem previousFiles = RtlHost.Files;
            RtlHost.Files = new ThrowingCreateFiles(previousFiles);
            try
            {
                // A playing victory logs its result while the map is synchronized, as a turn step is.
                using (run.Map.Synchronize())
                {
                    run.Map.GameOver(PlayerId.Player1, status: GameOverStatus.Won);
                }
            }
            finally
            {
                RtlHost.Files = previousFiles;
            }
        }
        finally
        {
            pack.Dispose();
        }

        Assert.Contains("Could not save Valley_Won.oacg", string.Join(separator: "\n", values: run.Warnings), comparisonType: StringComparison.Ordinal);
        GameOverEventLog result = Assert.Single(results);
        Assert.Equal(expected: PlayerId.Player1, actual: result.Player);
        Assert.Equal(expected: GameOverStatus.Won, actual: winner.GameOverStatus);
        Assert.Equal(expected: GameOverStatus.Lost, actual: other.GameOverStatus);
    }

    private sealed class ThrowingCreateFiles(IFileSystem inner) : DelegatingFileSystem(inner)
    {
        public override Stream Open(string path, FileOpenMode mode) => mode == FileOpenMode.Create
            ? throw new IOException("The test refuses the save write.")
            : Inner.Open(path, mode);
    }
}
