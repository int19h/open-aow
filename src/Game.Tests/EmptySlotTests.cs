using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Game.Draw;
using Aow.Game.World.Map;

namespace Aow.Game.Tests;

// Issue 334. A list of the engine empties the slot of an object that leaves it, so an ended list holds no
// object of the last world. A walk whose visit takes several children out goes on at the last one that is left.
[Collection("Engine")]
[EngineState]
public sealed class EmptySlotTests
{
    private sealed class Leaf() : EngineObject(null);

    private sealed class PlainSprite(int priority) : HexSprite(null!)
    {
        public Action? Moved { get; init; }

        public override int GetShowPriority() => priority;

        public override void MoveExclusive(in HexSpriteSenderInfo info) => Moved?.Invoke();
    }

    public static TheoryData<bool, bool> Walks => new() { { false, false }, { false, true }, { true, false }, { true, true } };

    private static CustomNode NewNode(bool isObservable) => isObservable ? new ObservableNode(null) : new OwningNode(null);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARemovedChildLeavesAnEmptySlot(bool isObservable)
    {
        CustomNode node = NewNode(isObservable);
        Leaf first = new();
        Leaf second = new();
        _ = node.AddChild(first);
        _ = node.AddChild(second);
        _ = node.RemoveChild(first);
        Assert.Same(second, node.GetChild(0));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => node.GetChild(1));
        Assert.Null(node.GetChildOrNull(1));
        node.Clear();
        Assert.Equal(0, node.Count);
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => node.GetChild(0));
        Assert.Null(node.GetChildOrNull(0));
        Assert.Null(node.GetChildOrNull(-1));
    }

    [Theory]
    [MemberData(nameof(Walks))]
    public void AWalkVisitsEachChildOnceWhenAVisitRemovesTwo(bool isObservable, bool isOwnedOnly)
    {
        CustomNode node = NewNode(isObservable);
        Leaf[] leaves = [.. Enumerable.Range(0, count: 4).Select(_ => new Leaf())];
        foreach (Leaf leaf in leaves)
        {
            leaf.Owner = node;
        }

        List<int> visited = [];
        node.ForEachBelow(new EngineNotice("Test", ownedOnly: isOwnedOnly), visit: child =>
        {
            visited.Add(Array.IndexOf(leaves, value: child));
            if (child == leaves[3])
            {
                _ = node.RemoveChild(leaves[3]);
                _ = node.RemoveChild(leaves[0]);
            }
        });
        Assert.Equal([3, 2, 1], visited);
    }

    [Fact]
    public void ASortedNodeEmptiesTheSlot()
    {
        SortedNode node = new(null);
        Leaf first = new();
        Leaf second = new();
        _ = node.AddSortChild(first, sortValue: 1);
        _ = node.AddSortChild(second, sortValue: 2);
        _ = node.RemoveChild(first);
        Assert.Same(second, node.Items[0].Child);
        Assert.Null(node.Items[1].Child);
        Assert.Equal(0, node.Items[1].SortValue);
    }

    [Fact]
    public void AVisibilityListEmptiesItsSlotsAndKeepsItsArray()
    {
        VisibilityList list = new(null);
        _ = list.AddSortChild(new PlainSprite(priority: 1), sortValue: 1);
        _ = list.AddSortChild(new PlainSprite(priority: 2), sortValue: 2);
        int capacity = list.Items.Length;
        list.QuickClear();
        Assert.Equal(0, list.StoredCount);
        Assert.Equal(capacity, list.Items.Length);
        Assert.All(list.Items, action: item => Assert.Null(item.Child));
    }

    [Fact]
    public void AFieldEmptiesTheSlotAndItsWalkSkipsWhatLeft()
    {
        MapField field = new(null);
        List<string> visited = [];
        PlainSprite bottom = new(priority: 1) { Moved = () => visited.Add("bottom") };
        PlainSprite middle = new(priority: 2) { Moved = () => visited.Add("middle") };
        PlainSprite upper = new(priority: 3) { Moved = () => visited.Add("upper") };
        PlainSprite? top = null;
        top = new(priority: 4)
        {
            Moved = () =>
            {
                visited.Add("top");
                _ = field.RemoveHexSprite(top);
                _ = field.RemoveHexSprite(bottom);
            }
        };
        foreach (PlainSprite sprite in new[] { bottom, middle, upper, top })
        {
            _ = field.AddHexSprite(sprite, hexNumber: 0);
        }

        field.MoveExclusive(this);
        Assert.Equal(["top", "upper", "middle"], visited);
        Assert.Equal(2, field.StoredCount);
        Assert.All(field.HexSpriteList.Skip(2), action: Assert.Null);
    }

    [Fact]
    public void ARaiseSkipsAHandlerThatAnotherOneRemoved()
    {
        EventStore<string> typed = new();
        EventStore plain = new();
        List<string> log = [];
        void LowerTyped(object? sender, string e) => log.Add("typed lower");
        void MiddleTyped(object? sender, string e) => log.Add("typed middle");
        void UpperTyped(object? sender, string e)
        {
            log.Add("typed upper");
            typed.Remove(UpperTyped);
            typed.Remove(MiddleTyped);
        }

        void LowerPlain(object? sender, EventArgs e) => log.Add("plain lower");
        void MiddlePlain(object? sender, EventArgs e) => log.Add("plain middle");
        void UpperPlain(object? sender, EventArgs e)
        {
            log.Add("plain upper");
            plain.Remove(UpperPlain);
            plain.Remove(MiddlePlain);
        }

        typed.Add(LowerTyped);
        typed.Add(MiddleTyped);
        typed.Add(UpperTyped);
        plain.Add(LowerPlain);
        plain.Add(MiddlePlain);
        plain.Add(UpperPlain);
        typed.Raise(null, e: "");
        plain.Raise(null, e: EventArgs.Empty);
        Assert.Equal(["typed upper", "typed lower", "plain upper", "plain lower"], log);
    }
}
