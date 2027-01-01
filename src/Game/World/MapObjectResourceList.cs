// Translated from HSEngine.pas.
using Aow.Engine.Nodes;
using Aow.Game.Catalog;
using Aow.Game.Magic;
using Aow.Game.World.Map;

namespace Aow.Game.World;

public sealed class MapObjectResourceList(CustomNode? owner) : ResourceCollection(owner), IChildList<MapObjectResource>
{
    // The map object resource in slot index, read as the original reads the list, without a range check.
    // AcceptsResource admits only a MapObjectResource, so the cast never fails.
    public new MapObjectResource this[int index] => GetChild<MapObjectResource>(index);

    protected sealed override bool AcceptsResource(EngineResource resource) => resource is MapObjectResource;

    int IChildSink<MapObjectResource>.AddChild(MapObjectResource child) => AddChild(child);

    public CatalogKey KeyOf(MapObjectResource resource)
    {
        int slot = FindChildIndex(resource);
        if (!ReferenceEquals(resource.Owner, this) || slot < 0)
        {
            throw new InvalidOperationException("A map object resource must have its place in a map object catalog before its key is read.");
        }

        string name = CatalogMaps.MapObjects.NameOf(resource.ResourceId, library: ListName)
            ?? $"{CatalogName.ForMapObject(resource, combat: ListName == "combat")}.{resource.ResourceId}";
        return new(CatalogKey.BaseModId, Name: name);
    }

    /// <summary>The place of the texts of the resource, or null when it has no permanent name.</summary>
    internal string? TextEntryOf(MapObjectResource resource)
        => CatalogMaps.MapObjects.NameOf(resource.ResourceId, library: ListName) is { } name
            ? $"{(ListName == "combat" ? "battleObjects" : "mapObjects")}.{name}"
            : null;

    public MapObjectResource? Find(CatalogKey key)
    {
        if (key.ModId == CatalogKey.BaseModId && CatalogMaps.MapObjects.FindName(key.Name, library: ListName) is { } row)
        {
            return FindResource<MapObjectResource>(row.OriginalIndex);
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

    private string ListName => Owner is GamePack pack && ReferenceEquals(this, pack.CombatResources) ? "combat" : "scenario";

    public sealed class ResourcesAccessor(MapObjectResourceList target)
    {
        public MapObjectResource this[int index] => target[index];
    }

    public ResourcesAccessor Resources => new(this);

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => ((IEnumerable<MapObjectResource>)this).GetEnumerator();
}
