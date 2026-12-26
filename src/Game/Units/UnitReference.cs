using Aow.Game.Catalog;
using Aow.Game.Magic;

namespace Aow.Game.Units;

/// <summary>A unit catalog reference with its original index retained for original-format persistence.</summary>
public sealed class UnitReference
{
    public UnitReference(int originalIndex)
    {
        OriginalIndex = originalIndex;
        Resource = null;
        KindKey = CatalogMaps.Units.NameOf(originalIndex) is { } name
            ? new CatalogKey(CatalogKey.BaseModId, Name: name)
            : null;
    }

    public UnitReference(UnitResource resource)
    {
        OriginalIndex = resource.UnitResourceIndex();
        Resource = resource;
        KindKey = resource.StableKey;
    }

    internal UnitReference(int originalIndex, UnitResource? resource)
        : this(originalIndex)
    {
        Resource = resource;
        if (resource is not null)
        {
            KindKey = resource.StableKey;
        }
    }

    internal UnitReference(CatalogKey kindKey, UnitResource? resource)
    {
        OriginalIndex = resource?.UnitResourceIndex() ?? CatalogMaps.Units.OriginalIndexOf(kindKey.Name) ?? -1;
        Resource = resource;
        KindKey = kindKey;
    }

    public int OriginalIndex { get; }
    public UnitResource? Resource { get; private set; }
    public CatalogKey? KindKey { get; }

    public UnitReference Resolve(UnitResourceList units)
    {
        if (Resource is null && KindKey is { } key && units.Find(key) is { } resource)
        {
            Resource = resource;
        }

        return this;
    }

    public override int GetHashCode() => OriginalIndex;
}
