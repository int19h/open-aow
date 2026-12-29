using Aow.Engine.Collections;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;

namespace Aow.Game.Tests;

public sealed class StableOrderTests
{
    [Fact]
    public void TextControlKeepsEqualItemsInInsertionOrder()
    {
        using TextControl control = new(null) { Holder = EngineFixture.Engine };
        TextControlItem high = Item(control, id: 2, name: "high");
        TextControlItem low = Item(control, id: 1, name: "low");
        TextControlItem tied = Item(control, id: 1, name: "tied");
        control.Sort();
        Assert.Same(low, control.ItemOrNull(0));
        Assert.Same(tied, control.ItemOrNull(1));
        Assert.Same(high, control.ItemOrNull(2));
    }

    [Fact]
    public void ReflectingPoolsKeepInsertionOrder()
    {
        using PlayerStructureList pools = new(null) { Holder = EngineFixture.Engine };
        ReflectingPool first = new(null) { Holder = EngineFixture.Engine };
        ReflectingPool second = new(null) { Holder = EngineFixture.Engine };
        ReflectingPool third = new(null) { Holder = EngineFixture.Engine };
        _ = pools.AddChild(first);
        _ = pools.AddChild(second);
        _ = pools.AddChild(third);
        Assert.Equal(0, ReflectingPool.ComparePools(first, third));
        pools.SortStable(ReflectingPool.ComparePools);
        Assert.Same(first, pools.GetChild(0));
        Assert.Same(second, pools.GetChild(1));
        Assert.Same(third, pools.GetChild(2));
    }

    private static TextControlItem Item(TextControl control, int id, string name)
    {
        TextControlItem item = new(control) { Id = id, Name = name };
        _ = item.Text.Add("line");
        return item;
    }
}
