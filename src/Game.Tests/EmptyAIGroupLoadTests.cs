using System.Reflection;
using Aow.Engine;
using Aow.Formats.Tree;
using Aow.Game.AI.Groups;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;

namespace Aow.Game.Tests;

// Issue 343. A load attach calls ValidateEmpty, and that call ends an empty group. Continuous
// play still holds the group. The port skips the call while a map loads. The emulation switch keeps it.
[Collection("Engine")]
[EngineState]
public sealed class EmptyAIGroupLoadTests
{
    [Fact]
    public void LoadKeepsAnEmptyGroup()
        => AssertEnd(emulate: false, loading: true, ended: false);

    [Fact]
    public void LoadEndsAnEmptyGroupWhenEmulating()
        => AssertEnd(emulate: true, loading: true, ended: true);

    [Fact]
    public void PlayEndsAnEmptyGroup()
        => AssertEnd(emulate: false, loading: false, ended: true);

    [Fact]
    public void AddUnitAfterLoadKeepsTheGroup()
    {
        using EmulatedOriginalBugs emulation = new(isOn: false);
        using MapScope scope = new();
        using LoadStatus status = new(loading: true);
        AIGroup group = Attach();
        Unit unit = new(null)
        {
            Holder = EngineFixture.Engine,
            UnitId = 11,
        };

        Assert.True(group.AddUnit(unit));

        Assert.False(group.IsDisposed);
        Assert.False(group.Status.Contains(AIGroupStatuses.Empty));
        Assert.True(group.Status.Contains(AIGroupStatuses.Activated));
        Troop troop = Assert.Single(group.Units);
        Assert.Equal(11, troop.UnitId);
        Assert.True(Listed(scope.Map, group));
    }

    [Fact]
    public void DeleteUnitAfterLoadStillEndsTheGroup()
    {
        using EmulatedOriginalBugs emulation = new(isOn: false);
        using MapScope scope = new();
        using LoadStatus status = new(loading: true);
        AIGroup group = Attach();
        Unit unit = new(null)
        {
            Holder = EngineFixture.Engine,
            UnitId = 11,
        };
        Assert.True(group.AddUnit(unit));

        Assert.True(group.DeleteUnit(unit));

        Assert.True(group.IsDisposed);
        Assert.True(group.Status.Contains(AIGroupStatuses.Empty));
        Assert.False(Listed(scope.Map, group));
    }

    // Issue 334, deviations.md section 290. The group lost its last unit while a hold kept it, and the save stored the mark.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALoadedGroupWithTheEmptyMarkLeavesWhenItsNextHoldEnds(bool getsUnit)
    {
        using EmulatedOriginalBugs emulation = new(isOn: false);
        using MapScope scope = new();
        AIGroup saved = new(null) { Holder = EngineFixture.Engine, GroupId = 41, Player = PlayerId.Player1 };
        saved.Activate();
        ObjectNode tree;
        using (saved.Hold())
        {
            saved.ValidateEmpty();
            Assert.True(saved.Status.Contains(AIGroupStatuses.Empty));
            tree = TreeWriter.Write(saved, factory: new EnginePersistableFactory(EngineFixture.Engine));
        }

        Assert.False(Listed(scope.Map, group: saved));

        AIGroup loaded = new(null) { Holder = EngineFixture.Engine };
        using (new LoadStatus(loading: true))
        {
            TreeReader.Read(tree, objectValue: loaded, factory: new EnginePersistableFactory(EngineFixture.Engine));
            loaded.Owner = scope.Map.AIGroupManager;
            loaded.AttachToEngineAfterChildren(EngineFixture.Engine);
            loaded.ApplyStoredLoad();
        }

        Assert.True(loaded.Status.Contains(AIGroupStatuses.Empty));
        Assert.True(Listed(scope.Map, group: loaded));
        using (loaded.Hold())
        {
            if (getsUnit)
            {
                Assert.True(loaded.AddUnit(new Unit(null) { Holder = EngineFixture.Engine, UnitId = 11 }));
            }

            Assert.True(Listed(scope.Map, group: loaded));
        }

        Assert.Equal(!getsUnit, actual: loaded.IsDisposed);
        Assert.Equal(getsUnit, actual: Listed(scope.Map, group: loaded));
        Assert.Equal(getsUnit ? 1 : 0, actual: scope.Map.AIGroupManager.Count);
    }

    private static void AssertEnd(bool emulate, bool loading, bool ended)
    {
        using EmulatedOriginalBugs emulation = new(isOn: emulate);
        using MapScope scope = new();
        using LoadStatus status = new(loading);
        AIGroup group = Attach();

        Assert.Equal(ended, actual: group.IsDisposed);
        Assert.Equal(ended, actual: group.Status.Contains(AIGroupStatuses.Empty));
        Assert.Equal(!ended, actual: Listed(scope.Map, group));
        if (!ended)
        {
            Assert.True(group.Status.Contains(AIGroupStatuses.Activated));
            Assert.False(group.Status.Contains(AIGroupStatuses.Empty));
        }
    }

    private static AIGroup Attach()
    {
        AIGroup group = new(null)
        {
            Holder = EngineFixture.Engine,
            GroupId = 41,
            Player = PlayerId.Player1,
        };
        group.AttachToEngineAfterChildren(EngineFixture.Engine);
        return group;
    }

    private static bool Listed(StrategicMap map, AIGroup group)
    {
        Player player = map.Players.GetPlayers(PlayerId.Player1) ?? throw new InvalidOperationException("Player 1 is missing.");
        return player.AIGroups.FindChildIndex(group) != -1;
    }

    private sealed class MapScope : IDisposable
    {
        private readonly IDisposable _previous = EngineFixture.UseMap(EngineFixture.Engine.StrategicMapOrNull);

        public MapScope()
        {
            Map = new StrategicMap(null, holder: EngineFixture.Engine);
            EngineFixture.SetMap(Map);
        }

        public StrategicMap Map { get; }

        public void Dispose()
        {
            Map.Dispose();
            _previous.Dispose();
        }
    }

    // The load bit is private state of the engine's map loads. The test sets it around the attach and puts the previous value back.
    private sealed class LoadStatus : IDisposable
    {
        private readonly FieldInfo _field = MemberNames.Field(typeof(GameEngine), name: "Status")
            ?? throw new InvalidOperationException("GameEngine has no Status field.");

        private readonly object? _previous;

        public LoadStatus(bool loading)
        {
            _previous = _field.GetValue(EngineFixture.Engine);
            HexSpriteEngineStatuses status = loading ? HexSpriteEngineStatuses.LoadingHsm : HexSpriteEngineStatuses.None;
            _field.SetValue(EngineFixture.Engine, value: status);
        }

        public void Dispose() => _field.SetValue(EngineFixture.Engine, value: _previous);
    }
}
