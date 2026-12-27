// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.AI.Groups;
using Aow.Game.Combat;
using Aow.Game.Magic.Abilities;
using Aow.Game.World.Map;

namespace Aow.Game.Units;

// The original's TUnitUserList derives from TUnitList. The port's list holds its troops as
// references in its node children (it routes messages to them and notifies their changes) and
// reads them through Units. AddUnit does not set the owner. A troop's owner stays where the
// caller left it, including this list when the caller sets that owner. The members below that
// carry a Unit.PAS line are TUnitList's part, with the reference writes TUnitUserList overrides.
public sealed class UnitUserList(CustomNode? owner) : ObservableNode(owner), IChildList<Troop>, IUnitHolder
{
    // The troop in slot index, without a range check.
    public Troop this[int index] => Units[index];

    // A unit user list takes troops only.
    protected sealed override bool AcceptsChild(EngineObject child) => child is Troop;

    int IChildSink<Troop>.AddChild(Troop child) => AddChild(child);

    /// <summary>The troops of this list.</summary>
    public UnitCollection Units => new(this);

    // Unit.PAS:2380
    public override void Clear()
    {
        // Pop from the back before dropping so re-entrant SetOwner(null) or notification callbacks
        // cannot find the same slot again, and any troop a callback adds during Clear is also drained.
        // Terminates for any callback that inserts finitely many troops (no product subscriber adds).
        while (Count > 0)
        {
            int index = Count - 1;
            Troop troop = this[index];
            DeleteChildAt(index);
            DropHeldTroop(troop);
        }
    }

    // Raw slot operations bypass holder pins, so they are barred on this list.
    public override void SetChild(int index, EngineObject? child)
        => throw new NotSupportedException("UnitUserList manages troop slots through AddUnit, SetUnit, DeleteUnit, RemoveChild, and Clear.");

    public override int DropChild(EngineObject child)
        => throw new NotSupportedException("UnitUserList manages troop slots through DeleteUnit, RemoveChild, and Clear.");

    public override void ClearChildren()
        => throw new NotSupportedException("UnitUserList manages troop slots through Clear.");

    // A scope troop ends when this list is its holder. A retired troop disposes when its last pin
    // releases. A scope troop another list owns stays alive.
    // Clear and SetUnit call this method. RemoveChild only gives the pin back, because SetOwner moves a
    // troop through it while the owner is still this list. The owner clear does not call SetOwner,
    // because SetOwner routes through RemoveChild.
    private void DropHeldTroop(Troop troop)
    {
        if (troop.IsDisposed)
        {
            troop.DropDisposedHolderPin();
            return;
        }

        if (troop.IsScopeTemporary && (troop.Owner is null || ReferenceEquals(troop.Owner, this)))
        {
            if (ReferenceEquals(troop.Owner, this))
            {
                troop.SetOwnerWithoutNotify(null);
            }

            troop.DiscardScope();
        }
        else
        {
            if (troop.IsRetired && ReferenceEquals(troop.Owner, this))
            {
                troop.SetOwnerWithoutNotify(null);
            }

            troop.ReleaseHolderPin();
        }
    }

    // The end of the list gives the holds back once. A map whose teardown failed ends its settings a second time.
    public override void Dispose()
    {
        if (!IsDisposed)
        {
            base.Dispose();
        }
    }

    // Unit.PAS:2184
    public override void DestroyAllChildren() => Clear();

    // Unit.PAS:2162
    public override int RemoveChild(EngineObject? child)
    {
        int result = base.RemoveChild(child);
        if (result != -1)
        {
            // Found in the list, so it is a troop.
            Troop troop = (Troop)child!;
            if (troop.IsDisposed)
            {
                troop.DropDisposedHolderPin();
            }
            else if (troop.IsScopeTemporary && troop.Owner is null)
            {
                // SetOwner moves a troop to a new owner through this path while the owner is still
                // this list, and the troop lives on with its new owner. A real removal ends a scope
                // troop through DeleteUnit, Clear or SetUnit instead.
                troop.DiscardScope();
            }
            else
            {
                troop.ReleaseHolderPin();
            }
        }

        return result;
    }

    // Unit.PAS:2167
    public override int AddChild(EngineObject? child)
    {
        // The check refuses a child that is not a troop before the troop is read.
        CheckChild(child);
        // A unit user list takes a troop, never an empty slot.
        Troop troop = (Troop)child!;
        if (CanAddUnit(troop))
        {
            troop.ThrowIfDisposed();
            int index = AppendChild(troop);
            _ = troop.AddHolderPin();

            if (UpdateCount == 0)
            {
                try
                {
                    RaiseChange(ObservableChange.Added(index, item: troop));
                }
                catch
                {
                    if (IndexOfChild(troop) != -1)
                    {
                        _ = base.DropChild(troop);
                        if (troop.IsDisposed)
                        {
                            troop.DropDisposedHolderPin();
                        }
                        else
                        {
                            troop.ReleaseHolderPin();
                        }
                    }

                    throw;
                }
            }

            return index;
        }

        return -1;
    }

    // Unit.PAS:2366
    public int GetStrength(DamageType damageType) => Units.GetStrength(damageType);

    // Unit.PAS:2373
    public int GetStrengthMax(DamageTypes damageTypes) => Units.GetStrengthMax(damageTypes);

    // Unit.PAS:2356
    public MapCoordinate GetLocation() => MapCoordinate.None;

    void IUnitHolder.NotifyChildChanged(Troop child) => NotifyChildChanged(child);

    // Unit.PAS:2338
    public void SortUnits() => Units.Sort();

    // Unit.PAS:2188
    public bool CanAddUnit(Troop troop) => troop.CanAddToList(Units);

    // Unit.PAS:2192
    public bool CanDeleteUnit(Troop troop) => true;

    // Unit.PAS:2386
    public bool AddUnit(Troop troop)
    {
        if (CanAddUnit(troop))
        {
            _ = AddChild(troop);
            return true;
        }

        return false;
    }

    // Unit.PAS:2396
    public bool DeleteUnit(Troop troop)
    {
        if (CanDeleteUnit(troop))
        {
            int removed = RemoveChild(troop);
            if (removed != -1 && troop is not null && troop.IsScopeTemporary && ReferenceEquals(troop.Owner, this))
            {
                // A real removal ends a scope troop this list owns. The owner clear does not call
                // SetOwner, because SetOwner routes through RemoveChild.
                troop.SetOwnerWithoutNotify(null);
                troop.DiscardScope();
            }

            return true;
        }

        return false;
    }

    // Unit.PAS:2201
    public bool AddUnits(UnitCollection units)
    {
        for (int index = units.Count - 1; index >= 0; index--)
        {
            _ = AddUnit(units.GetUnit(index));
        }

        return true;
    }

    // Unit.PAS:2406
    public void AddUnits(UnitCollection units, int selection)
    {
        for (int index = 0, last = units.Count - 1; index <= last; index++)
        {
            if (((1 << index) & selection) != 0)
            {
                _ = AddUnit(units.GetUnit(index));
            }
        }
    }

    // Unit.PAS:2217
    public int IndexOf(Troop? troop) => Units.IndexOf(troop);

    // Unit.PAS:2221
    public int IndexOfId(int id) => Units.IndexOfId(id);

    // Unit.PAS:2231
    public int IndexOfBehavior(GroupBehavior behavior) => Units.IndexOfBehavior(behavior);

    // Unit.PAS:2265
    public Troop? FindId(int id) => Units.FindId(id);

    // Unit.PAS:2277
    public Troop GetUnit(int index) => Units.GetUnit(index);
}
