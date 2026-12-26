// Translated from HSEngine.pas.
using Aow.Engine.Nodes;

namespace Aow.Game.World;

public sealed class MapObjectResourceList(CustomNode? owner) : ResourceCollection(owner), IChildList<MapObjectResource>
{
    // The map object resource in slot index, read as the original reads the list, without a range check.
    // AcceptsResource admits only a MapObjectResource, so the cast never fails.
    public new MapObjectResource this[int index] => GetChild<MapObjectResource>(index);

    protected sealed override bool AcceptsResource(EngineResource resource) => resource is MapObjectResource;

    int IChildSink<MapObjectResource>.AddChild(MapObjectResource child) => AddChild(child);

    // MAPOBJ.PAS:641
    public MapObjectResource GetMapObjectResource(int index) => this[index];

    public sealed class ResourcesAccessor(MapObjectResourceList target)
    {
        public MapObjectResource this[int index] => target.GetMapObjectResource(index);
    }

    public ResourcesAccessor Resources => new(this);

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => ((IEnumerable<MapObjectResource>)this).GetEnumerator();
}
