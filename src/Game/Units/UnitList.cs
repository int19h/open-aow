// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Combat;

using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Units;

// inherited FChildren, UpdateCount
public class UnitList(CustomNode? owner) : ObservableNode(owner), IChildList<Troop>, IUnitHolder
{
    // The troop in slot index, without a range check.
    public Troop this[int index] => Units[index];

    // A unit list takes troops only. A list of one kind of troop narrows that through
    // AcceptsTroop, and cannot widen it.
    protected sealed override bool AcceptsChild(EngineObject child) => child is Troop troop && AcceptsTroop(troop);

    protected virtual bool AcceptsTroop(Troop troop) => true;

    int IChildSink<Troop>.AddChild(Troop child) => AddChild(child);

    /// <summary>The troops of this list.</summary>
    public UnitCollection Units => new(this);

    // Unit.PAS:2177
    public override void Clear()
    {
        // A holder that disposes this list from a troop teardown has already cleared the slots.
        for (int i = Count - 1; !IsDisposed && i >= 0; i--)
        {
            Troop troop = this[i];
            // A battle hold only detaches. Its battle unit retires it. Every other leaver ends here.
            troop.ReleaseFromClearingHolder();
        }

        if (!IsDisposed)
        {
            ClearChildren();
        }
    }

    // Marks every troop in this list as a scope temporary. The caller discards the list inside
    // the same operation, and none of the troops enter play.
    internal void MarkScopeTemporaries()
    {
        for (int i = 0; i < Count; i++)
        {
            this[i].MarkScopeTemporary();
        }
    }

    // Unit.PAS:2184
    public override void DestroyAllChildren() => Clear();

    // Unit.PAS:2167
    public override int AddChild(EngineObject? child)
    {
        // The check refuses a child that is not a troop before the troop is read.
        CheckChild(child);
        // A unit list takes a troop, never an empty slot.
        Troop troop = (Troop)child!;
        if (CanAddUnit(troop))
        {
            troop.ThrowIfDisposed();
            return base.AddChild(troop);
        }
        else
        {
            return -1;
        }
    }

    // Unit.PAS:2362
    public virtual PlayerId? GetPlayer() => null;

    // Unit.PAS:2366
    public int GetStrength(DamageType damageType) => Units.GetStrength(damageType);

    // Unit.PAS:2356
    public virtual MapCoordinate GetLocation() => MapCoordinate.None;

    void IUnitHolder.NotifyChildChanged(Troop child) => NotifyChildChanged(child);

    // Unit.PAS:2188
    public virtual bool CanAddUnit(Troop troop) => troop.CanAddToList(Units);

    // Unit.PAS:2192
    public virtual bool CanDeleteUnit(Troop troop) => true;

    // Unit.PAS:2196
    public virtual bool AddUnit(Troop troop)
    {
        troop.SetOwner(this);
        return troop.Owner == this;
    }

    // Unit.PAS:2208
    public virtual bool DeleteUnit(Troop troop)
    {
        if (CanDeleteUnit(troop))
        {
            troop.SetOwner(null);
            troop.DiscardScope();
        }
        else
        {
            return false;
        }

        return true;
    }

    // Unit.PAS:2217
    public int IndexOf(Troop? troop) => Units.IndexOf(troop);

    // Unit.PAS:2221
    public int IndexOfId(int id) => Units.IndexOfId(id);

    // Unit.PAS:2265
    public Troop? FindId(int id) => Units.FindId(id);

    // Unit.PAS:2277
    public Troop GetUnit(int index) => Units.GetUnit(index);

    internal static int UnitsToIndependentRelation(UnitUserList units, int defaultRelation)
    {
        int relation = RelationCode.None;
        bool isSameRace = true;
        int unitIndex = units.Count;
        while (isSameRace && unitIndex != 0)
        {
            unitIndex -= 1;
            if (units[unitIndex].GetRace() is { } unitRaceIndex && unitRaceIndex != relation)
            {
                if (relation == RelationCode.None)
                {
                    relation = unitRaceIndex.TruncateToSByte();
                }
                else
                {
                    isSameRace = false;
                }
            }
        }

        if (isSameRace && relation == RelationCode.None)
        {
            relation = defaultRelation;
        }

        if (relation == RelationCode.None)
        {
            isSameRace = false;
        }

        unitIndex = units.Count;
        while (isSameRace && unitIndex != 0)
        {
            unitIndex -= 1;
            bool isCompatible = relation == units[unitIndex].GetRace();
            if (!isCompatible)
            {
                Alignment alignment = units[unitIndex].GetAlignment();
                isCompatible = units.GetEngine().GamePack.RaceResources.GetRaceResource(relation).Alignments.Contains(alignment.ToFlag());
            }

            isSameRace = isCompatible;
        }
        if (!isSameRace)
        {
            bool isEvil = true;
            bool isGood = true;
            bool isNeutral = true;
            unitIndex = 0;
            int last = units.Count - 1;
            for (; unitIndex <= last; unitIndex += 1)
            {
                Troop troop = units[unitIndex];
                Alignment alignmentAlignment = troop.GetAlignment();
                isEvil = isEvil && AlignmentTables.EvilAlignments.Contains(alignmentAlignment.ToFlag()) && (troop.GetRace() is null || alignmentAlignment is Alignment.Evil or Alignment.PureEvil);
                isGood = isGood && AlignmentTables.GoodAlignments.Contains(alignmentAlignment.ToFlag()) && (troop.GetRace() is null || alignmentAlignment is Alignment.PureGood or Alignment.Good);
                isNeutral = isNeutral && AlignmentTables.NeutralAlignments.Contains(alignmentAlignment.ToFlag());
            }

            return isGood && !isEvil ? RelationCode.Good : isEvil && !isGood ? RelationCode.Evil : RelationCode.Neutral;
        }
        else
        {
            return relation;
        }
    }
}
