// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Rtl;

namespace Aow.Game.World.Structures;

public sealed class ConstructionControlList(CustomNode? owner) : OwningNode(owner), IChildList<ConstructionControl>
{
    // The child in slot index, read as the original reads the list, without a range check.
    // AcceptsChild admits only a ConstructionControl, so the cast never fails.
    public ConstructionControl this[int index] => GetChild<ConstructionControl>(index);

    protected sealed override bool AcceptsChild(EngineObject child) => child is ConstructionControl;

    int IChildSink<ConstructionControl>.AddChild(ConstructionControl child) => AddChild(child);

    // AoWAb.PAS:5519
    public ConstructionControl GetConstructionControl(int index) => this[index];

    // AoWAb.PAS:5523
    public ConstructionControl? FindId(int id)
    {
        // Id is virtual. The list is read again after that call, as the loop read it.
        int index = this.FindLastIndex(id, match: static (sought, control) => control.Id() == sought);
        return index >= 0 ? this[index] : null;
    }

    // The caller names the control registered at the id. Another class throws. A missing id returns
    // null, as FindId does.
    public T? FindId<T>(int id) where T : ConstructionControl => (T?)FindId(id);
}
