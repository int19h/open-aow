// Translated from AoWE.pas.
using Aow.Engine.Collections;
using Aow.Engine.Nodes;
using Aow.Rtl;
using static Aow.Rtl.IntegerObjects;

namespace Aow.Game.Units;

public sealed class UnitGFXResourceList : ResourceCollection, IChildList<UnitGraphicsResource>
{
    // The unit graphics in slot index, read as the original reads the list, without a range check.
    // AcceptsResource admits only a UnitGraphicsResource, so the cast never fails.
    public new UnitGraphicsResource this[int index] => GetChild<UnitGraphicsResource>(index);

    protected sealed override bool AcceptsResource(EngineResource resource) => resource is UnitGraphicsResource;

    int IChildSink<UnitGraphicsResource>.AddChild(UnitGraphicsResource child) => AddChild(child);

    // UnitHS.PAS:133
    public UnitGFXResourceList(CustomNode? owner) : base(owner) => SetControlStyle(ControlStyles.SaveLoad | ControlStyles.FixedChild | EngineServices.KeepIndex);

    /// <summary>The resource under the index, or null when the game set has none.</summary>
    public UnitGraphicsResource? GetUnitGraphicsResourceOrNull(int index) => this.ItemOrNull<UnitGraphicsResource>(index);

    // UnitHS.PAS:144
    public void CreateUnitGraphicsSelectionList(DelphiStringCollection list)
    {
        list.Clear();
        for (int i = 0, last = Count - 1; i <= last; i++)
        {
            if (GetChild(i) is not null)
            {
                _ = list.AddObject(this[i].Name, item: IntToObject(i));
            }
        }
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => ((IEnumerable<UnitGraphicsResource>)this).GetEnumerator();
}
