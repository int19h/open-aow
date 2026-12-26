// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Catalog;
using Aow.Game.Magic;

namespace Aow.Game.Units;

public sealed class UnitResourceList : ResourceCollection, IChildList<UnitResource>
{
    private Dictionary<CatalogKey, UnitResource>? _byKey;
    private Dictionary<int, CatalogKey>? _keysBySlot;

    // The unit resource in slot index, read as the original reads the list, without a range check.
    // AcceptsResource admits only a UnitResource, so the cast never fails.
    public new UnitResource this[int index] => GetChild<UnitResource>(index);

    protected sealed override bool AcceptsResource(EngineResource resource) => resource is UnitResource;

    int IChildSink<UnitResource>.AddChild(UnitResource child) => AddChild(child);

    // UnitRes.PAS:206
    public UnitResourceList(CustomNode? owner) : base(owner) => SetControlStyle(ControlStyles.SaveLoad | ControlStyles.FixedChild | ControlStyles.ArrayMode);

    // UnitRes.PAS:212
    // A caller passes the index of a resource that the game set holds. Another index still reads as
    // null, and a reader that asks for one asks GetUnitResourceOrNull.
    public UnitResource GetUnitResource(int index) => (index >= 0 && index < Count ? this[index] : null)!;

    /// <summary>The resource under the index, or null when the game set has none.</summary>
    public UnitResource? GetUnitResourceOrNull(int index) => GetUnitResource(index);

    public CatalogKey KeyOf(UnitResource resource)
    {
        if (!ReferenceEquals(resource.Owner, this) || FindChildIndex(resource) < 0)
        {
            throw new InvalidOperationException("A unit resource must have its place in the unit catalog before its key is read.");
        }

        RefreshKeys();
        return _keysBySlot![FindChildIndex(resource)];
    }

    public void RefreshKeys()
    {
        if (_byKey is not null)
        {
            return;
        }

        Dictionary<CatalogKey, UnitResource> byKey = [];
        Dictionary<int, CatalogKey> keysBySlot = [];
        List<(int Position, string DerivedName)> earlierRows = [];
        for (int slot = 0; slot < Count; slot++)
        {
            if (this[slot] is not { } resource)
            {
                continue;
            }

            string derivedName = CatalogName.ForUnit(resource);
            string name = CatalogName.ForRow(CatalogMaps.Units, position: slot, derivedName: derivedName, earlierRows: earlierRows);
            CatalogKey key = new(CatalogKey.BaseModId, Name: name);
            if (!byKey.TryAdd(key, value: resource))
            {
                throw new InvalidOperationException($"The unit catalog contains '{key.Name}' more than once, including slot {slot}.");
            }

            keysBySlot.Add(slot, value: key);
            earlierRows.Add((slot, derivedName));
        }

        _byKey = byKey;
        _keysBySlot = keysBySlot;
    }

    public UnitResource? Find(CatalogKey key)
    {
        RefreshKeys();
        return _byKey!.GetValueOrDefault(key);
    }

    protected override void ChildrenChanged()
    {
        _byKey = null;
        _keysBySlot = null;
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => ((IEnumerable<UnitResource>)this).GetEnumerator();
}
