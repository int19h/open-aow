using Aow.Engine.Nodes;
using Aow.Game.AI.Groups;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Microsoft.Extensions.Logging;
using ErrorList = Aow.Game.Tests.TokenEventFailureTests.ErrorList;
using NetworkWorld = Aow.Game.Tests.NetworkTroopHoldTests.NetworkWorld;

namespace Aow.Game.Tests;

// Issue 693. One step of a computer player's turn start fails. The log names that step, and the player still moves.
[Collection("Engine")]
[EngineState]
public sealed class ComputerTurnStart693Tests
{
    private const string Failure = "The turn start failed.";
    private const string StepName = "turn started";

    [Fact]
    public void AFailedComputerTurnStartStillMoves()
    {
        ErrorList errors = new(LogLevel.Warning);
        using ILoggerFactory factory = LoggerFactory.Create(builder => builder.AddProvider(errors));
        using IDisposable loggerScope = RtlHost.IsolateLoggerFactory(factory);
        using NetworkWorld world = new(PlayMode.Turn, seatedPlayer: PlayerId.Player1, currentPlayer: PlayerId.Player1);
        StrategicMap map = world.Map;
        PlayerId computer = PlayerId.Player2;
        PrepareComputer(world, computer: computer);
        (Army army, _) = world.PlaceArmy(x: 2, y: 2, player: computer);
        CompleteStartCounter counter = new(map) { Holder = EngineFixture.Engine };
        List<string> messages = [];
        map.ShowingMessage += (_, args) => messages.Add(args.Info.Text);
        int starts = 0;
        map.TurnStarted += (_, args) =>
        {
            if (args.PlayerIndex != (sbyte)PlayerIdExtensions.ToOriginal(computer))
            {
                return;
            }

            starts += 1;
            throw new InvalidOperationException(Failure);
        };

        Exception? error = Record.Exception(() => map.PlayerControl.NewTurn(computer));

        Assert.Null(error);
        Assert.Equal(1, starts);
        Assert.Equal(1, counter.Count);
        Assert.Contains(errors.Entries, filter: entry => entry.Level == LogLevel.Warning && entry.EventId == 35_513 && entry.Error is InvalidOperationException && entry.Message.Contains(StepName, comparisonType: StringComparison.Ordinal));
        Assert.True(map.AIExecutor.Drives(computer));
        int cycles = map.AIExecutor.ProcessCycles;
        for (int step = 0; step < 200 && map.CurrentPlayer == computer; step++)
        {
            map.AIExecutor.Process();
            map.TokenManager.Process();
        }

        Assert.True(map.AIExecutor.ProcessCycles > cycles);
        Assert.NotEqual(computer, map.CurrentPlayer);
        Assert.False(army.IsDisposed);
        Assert.Contains("are moving", string.Join(" | ", values: messages), comparisonType: StringComparison.Ordinal);
    }

    [Fact]
    public void AFailedComputerTurnStartInASimultaneousGameStillDrivesThePlayer()
    {
        using NetworkWorld world = new(PlayMode.Simultaneous, seatedPlayer: PlayerId.Player1);
        StrategicMap map = world.Map;
        PlayerId computer = PlayerId.Player2;
        PrepareComputer(world, computer: computer);
        map.TurnStarted += (_, args) =>
        {
            if (args.PlayerIndex == (sbyte)PlayerIdExtensions.ToOriginal(computer))
            {
                throw new InvalidOperationException(Failure);
            }
        };

        Exception? error = Record.Exception(() => map.PlayerControl.NewTurn(computer));

        Assert.Null(error);
        Assert.True(map.AIExecutor.Drives(computer));
        int cycles = map.AIExecutor.ProcessCycles;
        map.AIExecutor.CaptureTokenCycles(1);
        map.AIExecutor.Process();
        Assert.True(map.AIExecutor.ProcessCycles > cycles);
    }

    [Fact]
    public void TheEmulatedComputerTurnStartStillStops()
    {
        using EmulatedOriginalBugs emulation = new(isOn: true);
        using NetworkWorld world = new(PlayMode.Turn, seatedPlayer: PlayerId.Player1, currentPlayer: PlayerId.Player1);
        StrategicMap map = world.Map;
        PlayerId computer = PlayerId.Player2;
        PrepareComputer(world, computer: computer);
        CompleteStartCounter counter = new(map) { Holder = EngineFixture.Engine };
        map.TurnStarted += (_, args) =>
        {
            if (args.PlayerIndex == (sbyte)PlayerIdExtensions.ToOriginal(computer))
            {
                throw new InvalidOperationException(Failure);
            }
        };

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => map.PlayerControl.NewTurn(computer));

        Assert.Equal(Failure, error.Message);
        Assert.Equal(0, counter.Count);
        Assert.False(map.AIExecutor.Drives(computer));
    }

    private static void PrepareComputer(NetworkWorld world, PlayerId computer)
    {
        StrategicMap map = world.Map;
        map.AIGroupManager.RegisterAIGroupClasses(
        [
            AIGroupClass.Of<DefenderAIGroup>(),
            AIGroupClass.Of<AggressorAIGroup>(),
            AIGroupClass.Of<ExpanderAIGroup>(),
            AIGroupClass.Of<ScorcherAIGroup>(),
            AIGroupClass.Of<NormalAIGroup>(),
            AIGroupClass.Of<SkirmishAIGroup>(),
            AIGroupClass.Of<PassiveAIGroup>(),
            AIGroupClass.Of<SuicidalAIGroup>(),
            AIGroupClass.Of<FortifyAIGroup>(),
            AIGroupClass.Of<TransportAIGroup>(),
            AIGroupClass.Of<HuntAIGroup>(),
        ]);
        map.Players[computer].PlayerType = PlayerType.Cpu3;
        world.Remote.SetConnectionMode(PlayerIdExtensions.ToOriginal(computer), mode: ConnectionMode.Global);
        world.Remote.SetSystemId(PlayerIdExtensions.ToOriginal(computer), systemId: 0);
        map.Players.Update();
        map.Players[PlayerId.Player1].DiplomaticRelations.SetDiplomaticRelation(computer, relation: DiplomaticRelation.Peace);
        map.Players[computer].DiplomaticRelations.SetDiplomaticRelation(PlayerId.Player1, relation: DiplomaticRelation.Peace);
    }

    private sealed class CompleteStartCounter(CustomNode? owner) : EngineObject(owner), ITurnCycle
    {
        public int Count { get; private set; }

        public NodeWalk CompleteTurnStartBeforeChildren(PlayerId? player)
        {
            Count += 1;
            return NodeWalk.Continue;
        }
    }
}
