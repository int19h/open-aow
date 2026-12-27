// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Catalog;
using Aow.Game.Magic;

namespace Aow.Game.Units;

public sealed class FaceResourceList : ResourceCollection, IChildList<FaceResource>
{
    // The face in slot index, read as the original reads the list, without a range check.
    // AcceptsResource admits only a FaceResource, so the cast never fails.
    public new FaceResource this[int index] => GetChild<FaceResource>(index);

    protected sealed override bool AcceptsResource(EngineResource resource) => resource is FaceResource;

    int IChildSink<FaceResource>.AddChild(FaceResource child) => AddChild(child);

    // Ability.PAS:520
    public FaceResourceList(CustomNode? owner) : base(owner) => SetControlStyle(ControlStyles.SaveLoad | ControlStyles.FixedChild | ControlStyles.ArrayMode);

    // Ability.PAS:540
    public FaceResource? GetFaceResource(int index) => index < Count && index >= 0 ? this[index] : null;

    public CatalogKey KeyOf(FaceResource resource)
    {
        int slot = FindChildIndex(resource);
        if (!ReferenceEquals(resource.Owner, this) || slot < 0)
        {
            throw new InvalidOperationException("A face resource must have its place in the face catalog before its key is read.");
        }

        string name = CatalogName.ForRow(CatalogMaps.Faces, position: slot, derivedName: CatalogName.ForFace(resource));
        return new(CatalogKey.BaseModId, Name: name);
    }

    public FaceResource? Find(CatalogKey key)
    {
        if (key.ModId == CatalogKey.BaseModId && CatalogMaps.Faces.FindName(key.Name) is { } row)
        {
            return GetFaceResource(row.OriginalIndex);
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

    // Ability.PAS:547
    public int PreviousFace(int index)
    {
        int result = index;
        bool isDeveloper = GetEngine().Registry.Developer;
        // { Original assumes the list contains a selectable face. }
        do
        {
            result -= 1;
            if (result < 0)
            {
                result = Count - 1;
            }
        }
        while (!(GetChild(result) is not null && (isDeveloper || !this[result].DeveloperOnly)));
        return result;
    }

    // Ability.PAS:561
    public int NextFace(int index)
    {
        int result = index;
        bool isDeveloper = GetEngine().Registry.Developer;
        // { Original assumes the list contains a selectable face. }
        do
        {
            result += 1;
            if (result >= Count)
            {
                result = 0;
            }
        }
        while (!(GetChild(result) is not null && (isDeveloper || !this[result].DeveloperOnly)));
        return result;
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => ((IEnumerable<FaceResource>)this).GetEnumerator();
}
