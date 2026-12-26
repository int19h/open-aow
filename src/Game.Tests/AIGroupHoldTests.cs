using Aow.Game.AI;
using Aow.Game.AI.Groups;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;

namespace Aow.Game.Tests;

// Issue 334. An AI group has no reference count. It leaves play when it is empty and no work holds it, and the tasks
// of a group control have one owner.
[Collection("Engine")]
[EngineState]
public sealed class AIGroupHoldTests
{
    [Fact]
    public void AnEmptyGroupStaysInPlayUntilItsLastHoldEnds()
    {
        using MapScope scope = new();
        AIGroup group = scope.CreateGroup();
        Unit unit = CreateUnit(unitId: 11);
        Assert.True(group.AddUnit(unit));
        AIGroupHold first = group.Hold();
        AIGroupHold second = group.Hold();

        Assert.True(group.DeleteUnit(unit));

        Assert.True(group.Status.Contains(AIGroupStatuses.Empty));
        Assert.True(scope.IsInPlay(group));
        first.Dispose();
        first.Dispose();
        Assert.True(scope.IsInPlay(group));
        second.Dispose();
        Assert.False(scope.IsInPlay(group));
        Assert.True(group.IsDisposed);
        Assert.Null(unit.Group);
    }

    [Fact]
    public void AGroupThatGetsAUnitAgainOutlivesItsHold()
    {
        using MapScope scope = new();
        AIGroup group = scope.CreateGroup();
        Unit unit = CreateUnit(unitId: 11);
        Assert.True(group.AddUnit(unit));
        using (group.Hold())
        {
            Assert.True(group.DeleteUnit(unit));
            Assert.True(group.AddUnit(unit));
        }

        Assert.True(scope.IsInPlay(group));
        Assert.True(group.DeleteUnit(unit));
        Assert.False(scope.IsInPlay(group));
    }

    [Fact]
    public void AHoldThatEndsAfterTheGroupDoesNothing()
    {
        using MapScope scope = new();
        AIGroup group = scope.CreateGroup();
        Assert.True(group.AddUnit(CreateUnit(unitId: 11)));
        AIGroupHold hold = group.Hold();

        scope.Map.AIGroupManager.Remove(group);

        Assert.True(group.IsDisposed);
        Assert.Empty(scope.Map.AIGroupManager.Groups);
        hold.Dispose();
        Assert.True(group.IsDisposed);
        Assert.Empty(scope.Map.AIGroupManager.Groups);
    }

    [Fact]
    public void AManagerDoesNotRemoveTheGroupOfAnother()
    {
        using MapScope scope = new();
        AIGroup group = new(null) { Holder = EngineFixture.Engine };

        _ = Assert.Throws<ArgumentException>(() => scope.Map.AIGroupManager.Remove(group));

        Assert.False(group.IsDisposed);
    }

    [Fact]
    public void AGroupControlHoldsItsGroup()
    {
        using MapScope scope = new();
        AIGroup group = scope.CreateGroup();
        Unit unit = CreateUnit(unitId: 11);
        Assert.True(group.AddUnit(unit));
        AIGroupControl control = group.CreateGroupControl();

        Assert.True(group.DeleteUnit(unit));

        Assert.True(scope.IsInPlay(group));
        control.Dispose();
        Assert.False(scope.IsInPlay(group));
    }

    [Fact]
    public void EachRecruitmentListHoldsTheGroupsOfItsEntries()
    {
        using MapScope scope = new();
        AIGroup group = scope.CreateGroup();
        Unit unit = CreateUnit(unitId: 11);
        Assert.True(group.AddUnit(unit));
        AIRecruitmentGroupList found = new(null) { Holder = EngineFixture.Engine };
        AIRecruitmentGroupList cooperating = new(null) { Holder = EngineFixture.Engine };
        AIRecruitmentGroup entry = new(null) { Holder = EngineFixture.Engine, Group = group };
        found.Add(entry);
        cooperating.Add(entry);
        Assert.True(group.DeleteUnit(unit));

        _ = found.RemoveChild(found.GetRecruitmentGroups(0));

        Assert.True(scope.IsInPlay(group));
        cooperating.Dispose();
        Assert.False(scope.IsInPlay(group));
    }

    // The transporter leaves its place before it becomes a unit, and the group is empty in between.
    [Fact]
    public void AGroupThatHasOnlyItsTransporterCanTakeItAsAUnit()
    {
        using MapScope scope = new();
        AIGroup group = scope.CreateGroup();
        using UnitUserList units = new(null) { Holder = EngineFixture.Engine };
        Unit transporter = CreateUnit(unitId: 11);
        Assert.True(units.AddUnit(transporter));
        group.AddTransporter(transporter);

        Assert.True(group.AddUnits(units.Units));

        Assert.True(scope.IsInPlay(group));
        Assert.Null(group.Transporter);
        Assert.Same(transporter, Assert.Single(group.Units));
    }

    [Fact]
    public void AControlEndsTheTaskThatItStarted()
    {
        using MapScope scope = new();
        AIGroup group = scope.CreateGroup();
        TaskControl control = new() { Holder = EngineFixture.Engine, Group = group };
        AIGroupTask first = new(null) { Holder = EngineFixture.Engine };
        AIGroupTask borrowed = new(null) { Holder = EngineFixture.Engine };
        AIGroupTask last = new(null) { Holder = EngineFixture.Engine };
        control.Start(first, setup: _ => { });
        Assert.True(first.Busy);

        control.ActivatePlugin(borrowed);

        Assert.True(first.IsDisposed);
        control.Start(last, setup: _ => Assert.False(last.Busy));
        Assert.False(borrowed.IsDisposed);
        Assert.True(last.Busy);
        control.Dispose();
        Assert.True(last.IsDisposed);
        borrowed.Dispose();
    }

    // The task never ran. It gives its units back at once, and the plugin that runs goes on.
    [Fact]
    public void ATaskWhoseSetupThrowsEndsAtOnce()
    {
        using MapScope scope = new();
        AIGroup group = scope.CreateGroup();
        TaskControl control = new() { Holder = EngineFixture.Engine, Group = group };
        AIGroupTask running = new(null) { Holder = EngineFixture.Engine };
        AIGroupRecruitControl failing = new(null) { Holder = EngineFixture.Engine };
        Unit unit = CreateUnit(unitId: 11);
        control.Start(running, setup: _ => { });

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => control.Start(failing, setup: _ =>
        {
            Assert.True(failing.Units.AddUnit(unit));
            unit.Retire();
            Assert.False(unit.IsDisposed);
            throw new InvalidOperationException("setup");
        }));

        Assert.Equal("setup", error.Message);
        Assert.True(failing.IsDisposed);
        Assert.True(unit.IsDisposed);
        Assert.False(running.IsDisposed);
        Assert.True(running.Busy);
        control.Dispose();
        Assert.True(running.IsDisposed);
    }

    // A picked production stays in the list of picks while the next search clears the candidates.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void APrototypeIsDiscardedWithTheLastListOfItsProduction(bool leavesCandidatesFirst)
    {
        AIGroupUnitProductionList picks = new(null) { Holder = EngineFixture.Engine };
        AIGroupUnitProductionList candidates = new(null) { Holder = EngineFixture.Engine, OtherList = picks };
        picks.OtherList = candidates;
        Unit prototype = CreateUnit(unitId: -1);
        prototype.MarkProductionPrototype();
        AIGroupUnitProduction production = new(null) { Holder = EngineFixture.Engine };
        production.SetU(prototype);
        _ = candidates.AddChild(production);
        _ = picks.AddChild(production);

        (leavesCandidatesFirst ? candidates : picks).Clear();

        Assert.False(prototype.IsDisposed);
        Assert.Same(prototype, production.Unit);
        (leavesCandidatesFirst ? picks : candidates).Dispose();
        Assert.True(prototype.IsDisposed);
        Assert.Null(production.UnitOrNull);
    }

    private static Unit CreateUnit(int unitId) => new(null) { Holder = EngineFixture.Engine, UnitId = unitId };

    private sealed class TaskControl() : AIGroupControl(null)
    {
        public void Start<T>(T task, Action<T> setup)
            where T : AIGroupTask
            => StartPlugin(task, setup);
    }

    private sealed class MapScope : IDisposable
    {
        private readonly IDisposable _previous = EngineFixture.UseMap(EngineFixture.Engine.StrategicMapOrNull);

        public MapScope()
        {
            Map = new StrategicMap(null, holder: EngineFixture.Engine);
            EngineFixture.SetMap(Map);
            Map.AIGroupManager.RegisterAIGroupClasses([AIGroupClass.Of<NormalAIGroup>()]);
        }

        public StrategicMap Map { get; }

        public AIGroup CreateGroup() => Map.AIGroupManager.CreateGroup(PlayerId.Player1, relation: 0, behavior: GroupBehavior.Normal);

        public bool IsInPlay(AIGroup group)
        {
            Player player = Map.Players.GetPlayers(PlayerId.Player1) ?? throw new InvalidOperationException("Player 1 is missing.");
            bool isListed = player.AIGroups.FindChildIndex(group) != -1;
            Assert.Equal(isListed, actual: Map.AIGroupManager.FindChildIndex(group) != -1);
            return isListed;
        }

        public void Dispose()
        {
            Map.Dispose();
            _previous.Dispose();
        }
    }
}
