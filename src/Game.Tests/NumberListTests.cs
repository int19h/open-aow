using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Game.Draw.Images;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;

namespace Aow.Game.Tests;

// The read past the end and the growing write of the Delphi number lists, and the unit index list
// that keeps its default (issue 456).
[Collection("Engine")]
public sealed class NumberListTests
{
    [Fact]
    public void ItemOrDefaultReadsInsideTheList()
    {
        List<int> items = [4, 5, 6];
        Assert.Equal(4, actual: items.ItemOrDefault(0, defaultValue: -1));
        Assert.Equal(6, actual: items.ItemOrDefault(2, defaultValue: -1));
    }

    [Fact]
    public void ItemOrDefaultReadsTheDefaultOutsideTheList()
    {
        List<int> items = [4, 5, 6];
        Assert.Equal(-1, actual: items.ItemOrDefault(-1, defaultValue: -1));
        Assert.Equal(-1, actual: items.ItemOrDefault(3, defaultValue: -1));
        Assert.Equal(9, actual: items.ItemOrDefault(int.MaxValue, defaultValue: 9));
        Assert.Equal(0, actual: new List<int>().ItemOrDefault(0, defaultValue: 0));
        Assert.Equal([4, 5, 6], items);
    }

    [Fact]
    public void SetGrowingWritesInsideTheListAndLeavesTheOthers()
    {
        List<int> items = [4, 5, 6];
        items.SetGrowing(1, value: 8, fill: -1);
        Assert.Equal([4, 8, 6], items);
    }

    [Fact]
    public void SetGrowingAtTheCountAppends()
    {
        List<int> items = [4];
        items.SetGrowing(1, value: 8, fill: -1);
        Assert.Equal([4, 8], items);
    }

    [Fact]
    public void SetGrowingPastTheEndFillsTheGapThenWrites()
    {
        List<int> items = [4];
        items.SetGrowing(4, value: 8, fill: -1);
        Assert.Equal([4, -1, -1, -1, 8], items);
        List<int> empty = [];
        empty.SetGrowing(2, value: 3, fill: 0);
        Assert.Equal([0, 0, 3], empty);
    }

    [Fact]
    public void SetGrowingRefusesANegativeIndex()
    {
        List<int> items = [4];
        ArgumentOutOfRangeException error = Assert.Throws<ArgumentOutOfRangeException>(() => items.SetGrowing(-1, value: 8, fill: 0));
        Assert.Null(error.ParamName);
        Assert.Equal("List index out of bounds (-1)", actual: error.Message);
        Assert.Equal([4], items);
    }

    // TByteList.Put grows through SetCount, which refuses a count above MaxListSize with the
    // formatted count and before the list changes.
    [Fact]
    public void SetGrowingRefusesAnIndexAtTheSizeBoundAndKeepsTheItems()
    {
        List<byte> items = [4, 5];
        ArgumentOutOfRangeException error = Assert.Throws<ArgumentOutOfRangeException>(() => items.SetGrowing(EngineServices.MaxListSize, value: (byte)8, fill: (byte)0));
        Assert.Null(error.ParamName);
        Assert.Equal("List count out of bounds (134217728)", actual: error.Message);
        Assert.Equal([4, 5], items);
    }

    [Fact]
    public void ByteHelpersReadAndGrowWithTheGivenDefault()
    {
        List<byte> items = [1, 2];
        Assert.Equal(2, actual: items.ItemOrDefault(1, defaultValue: (byte)3));
        Assert.Equal(3, actual: items.ItemOrDefault(2, defaultValue: (byte)3));
        Assert.Equal(3, actual: items.ItemOrDefault(-1, defaultValue: (byte)3));
        items.SetGrowing(4, value: (byte)9, fill: (byte)3);
        Assert.Equal([1, 2, 3, 3, 9], items);
    }

    [Fact]
    public void AUnitIndexListReadsItsDefaultPastTheEnd()
    {
        UnitIndexList list = new();
        list.Items.AddRange([3, 7]);
        Assert.Equal(7, actual: list.GetUnitIndex(1));
        Assert.Equal(-1, actual: list.GetUnitIndex(2));
        Assert.Equal(-1, actual: list.GetUnitIndex(-1));
        list.Default = 5;
        Assert.Equal(5, actual: list.GetUnitIndex(2));
    }

    // SortUnits removes the default entries, then sorts by the subtraction of levels with the Delphi
    // quicksort. Indexes 1 and 3 have the same level, and the quicksort leaves them in reverse order.
    [Fact]
    public void SortUnitsDropsTheDefaultsAndKeepsTheQuicksortTieOrder()
    {
        GamePack pack = EngineFixture.Engine.GamePack;
        using IDisposable scope = EngineFixture.UsePack(pack);
        UnitResourceList previous = pack.UnitResources;
        UnitResourceList resources = new(null) { Holder = EngineFixture.Engine };
        foreach (int level in (int[])[2, 1, 3, 1])
        {
            _ = new UnitResource(resources) { Level = level };
        }

        pack.UnitResources = resources;
        try
        {
            UnitIndexList list = new();
            list.Items.AddRange([0, -1, 1, 2, -1, 3]);
            list.SortUnits(EngineFixture.Engine);
            Assert.Equal([2, 0, 3, 1], list.Items);
        }
        finally
        {
            pack.UnitResources = previous;
            resources.Dispose();
        }
    }

    [Fact]
    public void ChildListAndListBoundsFollowTheirStorage()
    {
        PlayerCollection players = new(null);
        try
        {
            Assert.Same(players[0], players[0]);
            _ = Assert.Throws<ArgumentOutOfRangeException>(() => players[-1]);
            _ = Assert.Throws<ArgumentOutOfRangeException>(() => players[players.Count]);
            _ = Assert.Throws<ArgumentOutOfRangeException>(() => players[int.MaxValue]);
            Assert.Null(players.ItemOrNull(-1));
            Assert.Null(players.ItemOrNull(players.Count));
            Assert.Null(players.ItemOrNull(int.MaxValue));
        }
        finally
        {
            players.Dispose();
        }

        ImageSequenceList sequences = new(null, imageLibrary: null);
        ImageSequence sequence = new(sequences);
        sequences.Add(sequence);
        Assert.Same(sequence, sequences[0]);
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => sequences[-1]);
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => sequences[sequences.Count]);
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => sequences[int.MaxValue]);
        Assert.Null(sequences.ItemOrNull(-1));
        Assert.Null(sequences.ItemOrNull(sequences.Count));
        Assert.Null(sequences.ItemOrNull(int.MaxValue));
        sequences.RemoveAt(0);
        Assert.Null(sequences.ItemOrNull(0));
    }
}
