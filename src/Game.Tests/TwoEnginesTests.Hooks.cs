using Aow.Engine.Nodes;
using Aow.Formats;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Host;
using Aow.Game.Net;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.World.Map;

namespace Aow.Game.Tests;

// What runs in one engine leaves the other alone: the hooks of a host or a test, and the working data
// of a walk, a construction or a file read.
public sealed partial class TwoEnginesTests
{
    private sealed class IdleEvent : TokenEvent
    {
        internal IdleEvent(GameEngine engine)
            : base(null) => Holder = engine;

        public override ExecuteResult Execute(TokenExecutor executor) => ExecuteResult.Done;
    }

    // A sprite that reports its load and then runs the work the test gives it.
    private sealed class LoadingSprite(MapField field, Action loaded) : HexSprite(field)
    {
        public override bool MainLoaded()
        {
            loaded();
            return true;
        }
    }

    [Fact]
    public void AHookOfOneEngineIsNotSeenByAnother()
    {
        GameEngine hookedEngine = new(null);
        GameEngine plainEngine = new(null);
        EngineHooks hooks = hookedEngine.Hooks;
        hooks.DriveHumanSeats = true;
        hooks.SuppressAI = true;
        hooks.AddressAnimationPhase = 5;
        hooks.WaterVariantPhase = 3;
        hooks.Invariants.IsEnabled = false;
        List<object?> added = [];
        List<object?> executed = [];
        hooks.TokenEventAdded += (sender, _) => added.Add(sender);
        hooks.TokenEventExecuted += (sender, _) => executed.Add(sender);

        TokenExecutor hookedExecutor = new TokenManager(hookedEngine).TokenExecutor;
        TokenExecutor plainExecutor = new TokenManager(plainEngine).TokenExecutor;
        foreach (TokenExecutor executor in new[] { plainExecutor, hookedExecutor })
        {
            executor.AddSystemEvent(new IdleEvent(ReferenceEquals(executor, hookedExecutor) ? hookedEngine : plainEngine));
            _ = executor.ProcessSystemTokenEvents();
        }

        Assert.Same(hookedExecutor, Assert.Single(added));
        Assert.Same(hookedExecutor, Assert.Single(executed));
        Assert.True(hookedEngine.Hooks.HandSeatToAI(PlayerType.Human));
        Assert.False(plainEngine.Hooks.HandSeatToAI(PlayerType.Human));
        Assert.False(plainEngine.Hooks.SuppressAI);
        Assert.True(plainEngine.Hooks.Invariants.IsEnabled);
        EngineObject hookedObject = new(null) { Holder = hookedEngine };
        EngineObject plainObject = new(null) { Holder = plainEngine };
        Assert.Equal(5, FrameFixtureInputs.AnimationOffset(hookedObject));
        Assert.Equal(3, FrameFixtureInputs.WaterBasePhase(hookedObject));
        Assert.Equal((FrameFixtureInputs.Address(plainObject) >>> 2) & 0xFFFF, FrameFixtureInputs.AnimationOffset(plainObject));
        Assert.Equal(FrameFixtureInputs.Address(plainObject) >>> 3, FrameFixtureInputs.WaterBasePhase(plainObject));
    }

    [Fact]
    public void TheWorkingDataOfOneEngineIsNotSeenByAnother()
    {
        GameEngine firstEngine = new(null);
        GameEngine secondEngine = new(null);

        firstEngine.BattleLocation = new MapCoordinate(4, 7, MapLevel: 1);
        Assert.Equal(new MapCoordinate(0, 0, MapLevel: 0), secondEngine.BattleLocation);

        // The walk over the loaded sprites of one field starts the walk of a field of the other engine.
        List<string> loads = [];
        MapField secondField = new(null) { Holder = secondEngine };
        AddSprite(secondField, loaded: () => loads.Add("second engine"));
        AddSprite(secondField, loaded: () => loads.Add("second engine"));
        MapField firstField = new(null) { Holder = firstEngine };
        AddSprite(firstField, loaded: LoadBoth);
        AddSprite(firstField, loaded: LoadBoth);
        firstField.Loaded();
        Assert.Equal(2, loads.Count(static load => load == "first engine"));
        Assert.Equal(4, loads.Count(static load => load == "second engine"));

        // A full construction and a bare one do not share their mode.
        GameEngine fullEngine = GameEngine.Create(null);
        GameEngine bareEngine = new(null);
        Assert.True(fullEngine.EngineClasses.Count > bareEngine.EngineClasses.Count);
        Assert.Equal(firstEngine.EngineClasses.Count, bareEngine.EngineClasses.Count);

        void LoadBoth()
        {
            loads.Add("first engine");
            secondField.Loaded();
        }
    }

    // Each refusal comes back from the call that recorded it. Another thread's refusal is another record.
    [Fact]
    public void ARefusedFileIsNotSeenByAnotherThread()
    {
        FileLogRecord failure = FileBoundary.RecordLoadFailure("first.asg", profile: GameProfile.WorldMap, operation: "open", error: new InvalidDataException("The first game is broken."));
        FileLogRecord? otherFailure = null;
        Thread otherThread = new(() =>
        {
            otherFailure = FileBoundary.RecordLoadFailure("second.asg", profile: GameProfile.WorldMap, operation: "open", error: new InvalidDataException("The second game is broken."));
        });
        otherThread.Start();
        otherThread.Join();

        Assert.Equal("first.asg", failure.Path);
        Assert.NotNull(otherFailure);
        Assert.Equal("second.asg", otherFailure.Path);
        Assert.NotSame(failure, otherFailure);
    }

    private static void AddSprite(MapField field, Action loaded)
    {
        LoadingSprite sprite = new(field, loaded: loaded);
        Assert.Same(field, sprite.Owner);
    }
}
