// Translated from AoWE.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Units;

public sealed class UnitProductionList(CustomNode? owner) : OwningNode(owner), IChildList<UnitProduction>
{
    // The child in slot index, read as the original reads the list, without a range check.
    // AcceptsChild admits only an UnitProduction, so the cast never fails.
    public new UnitProduction this[int index] => GetChild<UnitProduction>(index);

    protected sealed override bool AcceptsChild(EngineObject child) => child is UnitProduction;

    int IChildSink<UnitProduction>.AddChild(UnitProduction child) => AddChild(child);

    /// <summary>The production in the slot, or null when the list has no such slot.</summary>
    public UnitProduction? GetItemOrNull(int index) => this.ItemOrNull(index);

    // Structur.PAS:20
    public void Add(int unitIndex, bool isResearched)
    {
        _ = new UnitProduction(this)
        {
            UnitIndex = unitIndex,
            Researched = isResearched
        };
    }

    // Structur.PAS:29
    public int IndexOf(int index)
        => this.FindLastIndex(index, match: static (sought, production) => sought == production.UnitIndex);

    // Structur.PAS:55
    public void SortOnLevel() => SortChildren<UnitProduction>(CompareUnitProductionLevel);

    private static int CompareUnitProductionLevel(UnitProduction leftProduction, UnitProduction rightProduction)
    {
        UnitProduction unitProduction = leftProduction;
        GamePack gamePack = leftProduction.Engine.GamePack;
        int leftLevel = (gamePack.UnitResources.GetUnitResourceOrNull(unitProduction.UnitIndex) is not null) ? (gamePack.UnitResources[unitProduction.UnitIndex].Level * 2) : 0;
        int rightLevel = (gamePack.UnitResources.GetUnitResourceOrNull(rightProduction.UnitIndex) is not null) ? (gamePack.UnitResources[rightProduction.UnitIndex].Level * 2) : 0;
        int comparison = leftLevel - rightLevel;
        if (comparison == 0)
        {
            comparison = leftProduction.UnitIndex - rightProduction.UnitIndex;
        }
        return comparison;
    }
}
