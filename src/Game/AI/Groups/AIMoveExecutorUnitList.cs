// Translated from AoWE.pas.
using System.Collections;
using Aow.Engine.Nodes;
using Aow.Game.Magic.Abilities;
using Aow.Game.Units;
using Aow.Rtl;

namespace Aow.Game.AI.Groups;

// children
public class AIMoveExecutorUnitList(CustomNode? owner) : OwningNode(owner), IChildList<AIMoveExecutorUnit>
{
    // The child in slot index, read as the original reads the list, without a range check.
    // AcceptsChild admits only an AIMoveExecutorUnit.
    public new AIMoveExecutorUnit this[int index] => GetChild<AIMoveExecutorUnit>(index);

    protected sealed override bool AcceptsChild(EngineObject child) => child is AIMoveExecutorUnit;

    int IChildSink<AIMoveExecutorUnit>.AddChild(AIMoveExecutorUnit child) => AddChild(child);

    // AIGroup.pas:4344
    public int IndexOfUnit(Troop? troop) => this.FindLastIndex(unit => unit.Troop == troop);

    private TroopView Troops => field ??= new TroopView(this);

    // AIGroup.pas:4366
    public TroopSelection ValidateSelection(TroopSelection units)
        => TroopSelection.Of(Troops, selected: units);

    // AIGroup.pas:4375
    public int SelectionCount(TroopSelection units) => ValidateSelection(units).Count;

    // AIGroup.pas:4386
    public AIMoveExecutorUnit? Transporter(TroopSelection units)
    {
        for (int i = 0, last = Math.Min(Count, Army.MaximumUnitsPerArmy) - 1; i <= last; i++)
        {
            if (units.Contains(this[i].Troop) && this[i].Troop.IsTransporter())
            {
                return this[i];
            }
        }

        return null;
    }

    // AIGroup.pas:4403
    public void SetMoveResult(TroopSelection units, AIMoveResult moveResult)
    {
        for (int i = 0, last = Math.Min(Count, Army.MaximumUnitsPerArmy) - 1; i <= last; i++)
        {
            AIMoveExecutorUnit unit = this[i];
            if (units.Contains(unit.Troop))
            {
                unit.MoveResult = moveResult;
            }
        }
    }

    // AIGroup.pas:4415
    public void SetTransportStatus(TroopSelection units, AIMoveExecutorTransportStatus status)
    {
        for (int i = 0, last = Math.Min(Count, Army.MaximumUnitsPerArmy) - 1; i <= last; i++)
        {
            AIMoveExecutorUnit unit = this[i];
            if (units.Contains(unit.Troop))
            {
                unit.TransportStatus = status;
            }
        }
    }

    // AIGroup.pas:4428
    public void SetStatus(TroopSelection units, AIMoveExecutorUnitStatus status)
    {
        for (int i = 0, last = Math.Min(Count, Army.MaximumUnitsPerArmy) - 1; i <= last; i++)
        {
            AIMoveExecutorUnit unit = this[i];
            if (units.Contains(unit.Troop))
            {
                unit.Status = status;
            }
        }
    }

    internal TroopSelection AllUnits() => TroopSelection.All(Troops);

    private sealed class TroopView(AIMoveExecutorUnitList units) : IReadOnlyList<Troop>
    {
        public int Count => Math.Min(units.Count, Army.MaximumUnitsPerArmy);

        public Troop this[int index] => index < Count ? units[index].Troop : throw new ArgumentOutOfRangeException(nameof(index));

        public IEnumerator<Troop> GetEnumerator()
        {
            for (int i = 0; i < Count; i++)
            {
                yield return this[i];
            }
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
