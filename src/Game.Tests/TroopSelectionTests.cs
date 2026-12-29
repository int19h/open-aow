using System.Reflection;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;

namespace Aow.Game.Tests;

[Collection("Engine")]
[EngineState]
public sealed class TroopSelectionTests
{
    [Fact]
    public void AllIsLiveAndAFullSnapshotKeepsItsOwnBits()
    {
        using UnitMapScope scope = new();
        using Army army = new(null) { Holder = EngineFixture.Engine };
        Unit first = new(null) { Holder = EngineFixture.Engine, UnitId = 11 };
        Unit second = new(null) { Holder = EngineFixture.Engine, UnitId = 12 };
        Assert.True(army.AddUnit(first));
        Assert.True(army.AddUnit(second));

        TroopSelection all = ArmySelectionMask.Read(army.Units, selection: 255);
        Assert.True(all.IsLiveAll);
        Assert.Equal(255, ArmySelectionMask.Write(all, units: army.Units));

        TroopSelection snapshot = ArmySelectionMask.Read(army.Units, selection: 0b11);
        Assert.False(snapshot.IsLiveAll);
        Assert.Equal(0b11, ArmySelectionMask.Write(snapshot, units: army.Units));

        Unit third = new(null) { Holder = EngineFixture.Engine, UnitId = 13 };
        Assert.True(army.AddUnit(third));
        Assert.Equal(3, all.Count);
        Assert.Equal(2, snapshot.Count);
        Assert.Equal(255, ArmySelectionMask.Write(all, units: army.Units));
        Assert.Equal(0b11, ArmySelectionMask.Write(snapshot, units: army.Units));
    }

    [Fact]
    public void SnapshotValidationOrdersAndDeduplicatesByReference()
    {
        using UnitMapScope scope = new();
        using Army army = new(null) { Holder = EngineFixture.Engine };
        Unit first = new(null) { Holder = EngineFixture.Engine, UnitId = 21 };
        Unit second = new(null) { Holder = EngineFixture.Engine, UnitId = 22 };
        Unit outsider = new(null) { Holder = EngineFixture.Engine, UnitId = 23 };
        Assert.True(army.AddUnit(first));
        Assert.True(army.AddUnit(second));

        TroopSelection selection = TroopSelection.Of(army.Units, selected: [second, first, second, outsider]);
        Assert.Equal([first, second], selection.ToArray());
        Assert.True(selection.SameUnits(TroopSelection.Of(army.Units, selected: [second, first])));
        _ = Assert.Single(selection.Except(first));
        Assert.Equal(2, selection.Including(outsider).Count);
    }

    [Fact]
    public void StructEnumeratorAllocatesNothing()
    {
        using UnitMapScope scope = new();
        using Army army = new(null) { Holder = EngineFixture.Engine };
        Unit unit = new(null) { Holder = EngineFixture.Engine, UnitId = 31 };
        Assert.True(army.AddUnit(unit));
        TroopSelection selection = TroopSelection.All(army);
        Assert.True(typeof(TroopSelection).GetMethod("GetEnumerator")!.ReturnType.IsValueType);
        TroopSelection.Enumerator warmup = selection.GetEnumerator();
        _ = warmup.MoveNext();

        long before = GC.GetAllocatedBytesForCurrentThread();
        int count = 0;
        for (int i = 0; i < 100; i++)
        {
            foreach (Troop troop in selection)
            {
                count += ReferenceEquals(troop, unit) ? 1 : 0;
            }
        }

        long after = GC.GetAllocatedBytesForCurrentThread();
        Assert.Equal(100, count);
        Assert.Equal(before, after);
    }

    [Fact]
    public void ConcealedSelectionKeepsIdentityWhenAnEarlierUnitLeaves()
    {
        using UnitMapScope scope = new();
        using Army army = new(null) { Holder = EngineFixture.Engine };
        Unit concealed = new(null) { Holder = EngineFixture.Engine, UnitId = 41, Player = PlayerId.Player2 };
        Unit visible = new(null) { Holder = EngineFixture.Engine, UnitId = 42, Player = PlayerId.Player2 };
        Assert.True(army.AddUnit(concealed));
        Assert.True(army.AddUnit(visible));
        typeof(Army).GetProperty(nameof(Army.ConcealedUnits))!.SetValue(army, value: TroopSelection.Of(army.Units, selected: [concealed]));
        Assert.Equal(1, army.ConcealedUnitsCount());

        using (army.BeginUpdate())
        {
            _ = army.RemoveChild(concealed);
            Assert.Equal(0, army.ConcealedUnitsCount());
            Assert.False(army.ConcealedUnits.Contains(visible));
        }
    }
}
