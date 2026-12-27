// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Catalog;
using Aow.Game.Magic;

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

    // UnitHS.PAS:138
    // A caller passes the index of a resource that the game set holds. Another index still reads as
    // null, and a reader that asks for one asks GetUnitGraphicsResourceOrNull.
    public UnitGraphicsResource GetUnitGraphicsResource(int index) => (index >= 0 && index < Count ? this[index] : null)!;

    /// <summary>The resource under the index, or null when the game set has none.</summary>
    public UnitGraphicsResource? GetUnitGraphicsResourceOrNull(int index) => GetUnitGraphicsResource(index);

    public CatalogKey KeyOf(UnitGraphicsResource resource)
    {
        int slot = FindChildIndex(resource);
        if (!ReferenceEquals(resource.Owner, this) || slot < 0)
        {
            throw new InvalidOperationException("A unit graphic must have its place in the unit graphics catalog before its key is read.");
        }

        string name = CatalogName.ForRow(CatalogMaps.UnitGraphics, position: slot, derivedName: CatalogName.ForUnitGraphics(resource));
        return new(CatalogKey.BaseModId, Name: name);
    }

    public UnitGraphicsResource? Find(CatalogKey key)
    {
        if (key.ModId == CatalogKey.BaseModId && CatalogMaps.UnitGraphics.FindName(key.Name) is { } row)
        {
            return GetUnitGraphicsResourceOrNull(row.OriginalIndex);
        }

        for (int slot = 0; slot < Count; slot++)
        {
            if (this[slot] is { } resource && resource.StableKey == key)
            {
                return resource;
            }
        }

        return null;
    }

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
