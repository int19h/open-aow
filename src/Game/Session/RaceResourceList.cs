// Translated from AoWE.pas.
using Aow.Engine.Nodes;
using Aow.Game.Catalog;
using Aow.Game.Magic;

namespace Aow.Game.Session;

public sealed class RaceResourceList : ResourceCollection, IChildList<RaceResource>
{
    // The race resource in slot index, read as the original reads the list, without a range check.
    // AcceptsResource admits only a RaceResource, so the cast never fails.
    public new RaceResource this[int index] => GetChild<RaceResource>(index);

    protected sealed override bool AcceptsResource(EngineResource resource) => resource is RaceResource;

    int IChildSink<RaceResource>.AddChild(RaceResource child) => AddChild(child);

    // PlayerC.PAS:1890
    public RaceResourceList(CustomNode? owner) : base(owner) => SetControlStyle(ControlStyles.SaveLoad | ControlStyles.FixedChild | ControlStyles.ArrayMode);

    public CatalogKey KeyOf(RaceResource resource)
    {
        int slot = FindChildIndex(resource);
        if (!ReferenceEquals(resource.Owner, this) || slot < 0)
        {
            throw new InvalidOperationException("A race resource must have its place in the race catalog before its key is read.");
        }

        List<(int Position, string DerivedName)> earlierRows = [];
        for (int index = 0; index < slot; index++)
        {
            if (this[index] is { } earlier)
            {
                earlierRows.Add((index, CatalogName.ForRace(earlier)));
            }
        }

        string name = CatalogName.ForRow(CatalogMaps.Races, position: slot, derivedName: CatalogName.ForRace(resource), earlierRows: earlierRows);
        return new(CatalogKey.BaseModId, Name: name);
    }

    // PlayerC.PAS:1896
    // A caller passes a race of the game set. Another index still reads as null, and a reader that asks
    // for one asks FindRaceResource.
    public RaceResource GetRaceResource(int index) => (index < GetCount() && index >= 0 ? this[index] : null)!;

    /// <summary>The resource of the race, or null when the game set has none.</summary>
    public RaceResource? FindRaceResource(int index) => GetRaceResource(index);

    // PlayerC.PAS:1903
    public int GetMaxRaceIndex()
    {
        int result = Count - 1;
        while (result > 0 && GetChild(result) is null)
        {
            result -= 1;
        }

        return result;
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => ((IEnumerable<RaceResource>)this).GetEnumerator();
}
