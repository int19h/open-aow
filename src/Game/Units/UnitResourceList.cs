// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Formats.Tree;
using Aow.Game.Catalog;
using Aow.Game.Magic;

namespace Aow.Game.Units;

public sealed class UnitResourceList : ResourceCollection, IChildList<UnitResource>
{
    private Dictionary<CatalogKey, UnitResource>? _byKey;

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

    public void RefreshKeys()
    {
        if (_byKey is not null)
        {
            return;
        }

        Dictionary<CatalogKey, UnitResource> byKey = [];
        for (int slot = 0; slot < Count; slot++)
        {
            if (this[slot] is not { } resource)
            {
                continue;
            }

            if (resource.AssignedStableKey is not { } key)
            {
                string name = CatalogMaps.Units.NameOf(slot) ?? CatalogName.ForUnitEntry(resource);
                key = new(CatalogKey.BaseModId, Name: name);
                resource.AssignStableKey(key);
            }

            if (!byKey.TryAdd(key, value: resource))
            {
                throw new InvalidOperationException($"The unit catalog contains '{key.Name}' more than once, including slot {slot}.");
            }
        }

        _byKey = byKey;
    }

    public override void MainPersist(IPersister persister)
    {
        base.MainPersist(persister);
        if (persister.Loading)
        {
            _byKey = null;
            RefreshKeys();
        }
    }

    public override int AddChild(EngineObject? child)
    {
        int result = base.AddChild(child);
        _byKey = null;
        return result;
    }

    public override void SetChild(int index, EngineObject? child)
    {
        base.SetChild(index, child);
        _byKey = null;
    }

    public UnitResource? Find(CatalogKey key)
    {
        RefreshKeys();
        return _byKey!.GetValueOrDefault(key);
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => ((IEnumerable<UnitResource>)this).GetEnumerator();
}
