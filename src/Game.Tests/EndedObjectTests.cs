using System.Reflection;
using Aow.Engine.Nodes;
using Aow.Game.AI.Groups;
using Aow.Game.Combat;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.Video;
using Aow.Game.World.Map;

namespace Aow.Game.Tests;

// Issue 334. Each object with a real end says that it ended, at the moment that its readers count on.
[Collection("Engine")]
[EngineState]
public sealed class EndedObjectTests
{
    // The roots mark the end in their Dispose, so an override that leaves out the base call loses the mark.
    // MapField is the one that does. It marks the end itself, and the test below holds it.
    [Fact]
    public void EveryDisposeOfARootReachesTheMark()
    {
        Assembly[] assemblies = [typeof(Component).Assembly, typeof(EngineObject).Assembly, typeof(Platform.MainForm).Assembly];
        (IReadOnlyList<Type> overriding, IReadOnlyList<Type> without) = DisposeWithoutBaseCall(assemblies);
        Assert.True(overriding.Count > 100, userMessage: $"Only {overriding.Count} types were found.");
        Assert.Equal([typeof(MapField)], without);
    }

    // The scan tells the base call from the end of a child, and the types of one name from each other.
    [Fact]
    public void TheDisposeScanFindsEveryShapeWithoutABaseCall()
    {
        (_, IReadOnlyList<Type> without) = DisposeWithoutBaseCall([typeof(EndedObjectTests).Assembly]);
        Assert.Equal([typeof(EndsOnlyAChild), typeof(EndsOnlyAChildInAStep), typeof(EndsOnlyAComponent), typeof(SameName.Without.Ending)],
            without.Where(type => type.FullName!.StartsWith(typeof(EndedObjectTests).FullName!, comparisonType: StringComparison.Ordinal)));
    }

    // The types under a root that declare a Dispose, and those among them that never call the Dispose of their base.
    private static (IReadOnlyList<Type> Overriding, IReadOnlyList<Type> WithoutBaseCall) DisposeWithoutBaseCall(IReadOnlyList<Assembly> assemblies)
    {
        (IReadOnlyList<SoundDrawScan.MethodCalls> methods, _) = SoundDrawScan.Read(AppContext.BaseDirectory, assemblies: assemblies.Select(assembly => assembly.GetName().Name!));
        ILookup<(string, string), SoundDrawScan.Callee> calls = methods
            .SelectMany(method => method.Callees.Select(callee => (Key: (method.FullTypeName, method.Site), Callee: callee)))
            .ToLookup(pair => pair.Key, pair => pair.Callee);
        Type[] overriding = [.. assemblies
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsSubclassOf(typeof(EngineObject)) || type.IsSubclassOf(typeof(Component)))
            .Where(type => type.GetMethod("Dispose", bindingAttr: BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly, types: []) is not null)
            .OrderBy(type => type.FullName, comparer: StringComparer.Ordinal)];
        return (overriding, [.. overriding.Where(type => !CallsBase(type, method: "Dispose"))]);

        // A base call in a lambda goes through a method that the compiler makes and names <>n__0.
        bool CallsBase(Type type, string method) => calls[(type.FullName!, $"{type.Name}.{method}")].Any(callee => IsBaseDispose(type, callee)
            || (callee.FullTypeName == type.FullName && callee.Name.StartsWith("<>n__", comparisonType: StringComparison.Ordinal) && CallsBase(type, method: callee.Name)));
    }

    private static bool IsBaseDispose(Type type, SoundDrawScan.Callee callee)
    {
        if (callee.IsVirtual || callee.Name != "Dispose")
        {
            return false;
        }

        Type ancestor = type;
        while (ancestor != typeof(EngineObject) && ancestor != typeof(Component))
        {
            ancestor = ancestor.BaseType!;
            if (callee.FullTypeName == (ancestor.IsGenericType ? ancestor.GetGenericTypeDefinition() : ancestor).FullName)
            {
                return true;
            }
        }

        return false;
    }

    [Fact]
    public void AFieldThatLeavesOutTheBaseCallMarksItsEnd()
    {
        MapField field = new(null);
        Assert.False(field.IsDisposed);
        field.Dispose();
        Assert.True(field.IsDisposed);
    }

    // The army and the list decide by the flag whether a troop gives its hold back or only drops it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ATroopIsMarkedAfterItLeavesItsOwnerAndATemporaryBefore(bool isTemporary)
    {
        ProbeUnit unit = new();
        if (isTemporary)
        {
            unit.MarkScopeTemporary();
        }

        // The constructor sets the owner too.
        unit.WasDisposedAtLeave.Clear();
        unit.Dispose();
        Assert.Equal([isTemporary], unit.WasDisposedAtLeave);
        Assert.True(unit.IsDisposed);
        unit.Dispose();
        _ = Assert.Single(unit.WasDisposedAtLeave);
    }

    [Fact]
    public void AListIsAliveWhileItsChildrenEnd()
    {
        ObservableNode list = new(null);
        ProbeChild child = new(list);
        list.Dispose();
        Assert.True(child.IsDisposed);
        Assert.Equal([false], child.WasListDisposed);
        Assert.True(list.IsDisposed);
    }

    [Fact]
    public void AComponentIsMarkedAfterItsChildren()
    {
        Component owner = new();
        ProbeComponent child = new(owner);
        owner.Dispose();
        Assert.True(child.IsDisposed);
        Assert.Equal([false], child.WasOwnerDisposed);
        Assert.True(owner.IsDisposed);
        owner.Dispose();
        Assert.True(owner.IsDisposed);
    }

    [Fact]
    public void AnEndedPredictorTakesNoUnitAndNoWall()
    {
        CombatPredictor predictor = new(EngineFixture.Engine);
        Unit unit = new(null) { Holder = EngineFixture.Engine };
        predictor.Dispose();
        predictor.Dispose();
        Assert.True(predictor.IsDisposed);
        _ = Assert.Throws<ObjectDisposedException>(() => predictor.AddUnit(unit));
        _ = Assert.Throws<ObjectDisposedException>(() => predictor.AddOpponent(unit, behindWall: 0));
        _ = Assert.Throws<ObjectDisposedException>(() => predictor.AddWall(WallType.Wood));
        _ = Assert.Throws<ObjectDisposedException>(() => predictor.Execute());
        Assert.Empty(predictor.Sides[0]);
        Assert.Empty(predictor.Sides[1]);

        CombatPredictorUnit slot = new();
        slot.Dispose();
        slot.Dispose();
        Assert.True(slot.IsDisposed);
        _ = Assert.Throws<ObjectDisposedException>(() => slot.Setup(unit, predictor, side: 0));
    }

    [Fact]
    public void AnEndedDefenseSelectorDoesNotSearch()
    {
        GroupDefenseSelector selector = new(EngineFixture.Engine);
        selector.Dispose();
        selector.Dispose();
        Assert.True(selector.IsDisposed);
        _ = Assert.Throws<ObjectDisposedException>(() => selector.Execute(new AIGroup(null) { Holder = EngineFixture.Engine }, 0, 0, mapLevel: 0, units: null));
    }

    [Fact]
    public void AnEndedViewerStartsNoReplay()
    {
        CombatViewer viewer = new(EngineFixture.Engine);
        viewer.Dispose();
        viewer.Dispose();
        Assert.True(viewer.IsDisposed);
        _ = Assert.Throws<ObjectDisposedException>(() => viewer.Initialize(new CombatLogbook(null) { Holder = EngineFixture.Engine }));
        _ = Assert.Throws<ObjectDisposedException>(viewer.Play);
    }

    [Fact]
    public void AnEndedTokenManagerTakesNoPlayer()
    {
        TokenManager manager = new(EngineFixture.Engine);
        manager.CreatePlayer(PlayerId.Player1);
        manager.Dispose();
        manager.Dispose();
        Assert.True(manager.IsDisposed);
        Assert.True(manager.TokenExecutor.IsDisposed);
        _ = Assert.Throws<ObjectDisposedException>(() => manager.CreatePlayer(PlayerId.Player1));
        _ = Assert.Throws<ObjectDisposedException>(() => manager.CreateTokenControl(PlayerId.Player1));
        _ = Assert.Throws<ObjectDisposedException>(() => manager.Initialize(new PlayerCommunicator(null, engine: EngineFixture.Engine) { Holder = EngineFixture.Engine }));
        Assert.Equal(0, manager.Count);
    }

    [Fact]
    public void AnEndedFilmDoesNotPlayAndItsFileIsNotRead()
    {
        byte[] data = FilmData.Avi([FilmData.KeyFrame, FilmData.MotionFrame], sound: new byte[16]);
        FilmPlayer film = new(new MemoryStream(data), clock: new SystemClock());
        film.Dispose();
        film.Dispose();
        Assert.True(film.IsDisposed);
        _ = Assert.Throws<ObjectDisposedException>(() => film.Play(soundSystem: null));
        Assert.False(film.IsPlaying);

        AviFile file = new(new MemoryStream(data));
        file.Dispose();
        file.Dispose();
        Assert.True(file.IsDisposed);
        _ = Assert.Throws<ObjectDisposedException>(() => file.ReadFrame(0).Length);
        _ = Assert.Throws<ObjectDisposedException>(() => file.ReadSound(0, data: new byte[4]));
    }

    private sealed class EndsOnlyAChild(EngineObject child) : EngineObject(null)
    {
        public override void Dispose() => child.Dispose();
    }

    private sealed class EndsOnlyAChildInAStep(EngineObject child) : EngineObject(null)
    {
        public override void Dispose()
        {
            Action step = child.Dispose;
            step();
        }
    }

    private sealed class EndsOnlyAComponent(Component child) : Component(null)
    {
        public override void Dispose() => child.Dispose();
    }

    private sealed class EndsInAStep(EngineObject child) : EngineObject(null)
    {
        public override void Dispose()
        {
            // The captured local puts the lambda in a class of its own.
            EngineObject ended = child;
            Array.ForEach([1], action: _ =>
            {
                ended.Dispose();
                base.Dispose();
            });
        }
    }

    // Two types of one name. The end of the second does not count for the first.
    private static class SameName
    {
        internal static class Without
        {
            internal sealed class Ending(EngineObject child) : EngineObject(null)
            {
                public override void Dispose() => child.Dispose();
            }
        }

        internal static class With
        {
            internal sealed class Ending(EngineObject child) : EngineObject(null)
            {
                public override void Dispose()
                {
                    child.Dispose();
                    base.Dispose();
                }
            }
        }
    }

    private sealed class ProbeUnit : Unit
    {
        public List<bool> WasDisposedAtLeave { get; } = [];

        public ProbeUnit() : base(null) => Holder = EngineFixture.Engine;

        public override void SetOwner(CustomNode? owner)
        {
            WasDisposedAtLeave?.Add(IsDisposed);
            base.SetOwner(owner);
        }
    }

    private sealed class ProbeChild(ObservableNode list) : EngineObject(list)
    {
        public List<bool> WasListDisposed { get; } = [];

        public override void Dispose()
        {
            WasListDisposed.Add(((ObservableNode)Owner!).IsDisposed);
            base.Dispose();
        }
    }

    private sealed class ProbeComponent(Component owner) : Component(owner)
    {
        // The owner lets a child go before it ends the child, so the child remembers it.
        private readonly Component _firstOwner = owner;

        public List<bool> WasOwnerDisposed { get; } = [];

        public override void Dispose()
        {
            WasOwnerDisposed.Add(_firstOwner.IsDisposed);
            base.Dispose();
        }
    }
}
