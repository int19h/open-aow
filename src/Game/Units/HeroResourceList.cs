// Translated from AoWE.pas.
using Aow.Engine;
using Aow.Engine.Nodes;
using Aow.Game.Catalog;
using Aow.Game.Magic;
using Aow.Rtl;
using static Aow.Rtl.IntegerObjects;

namespace Aow.Game.Units;

public sealed class HeroResourceList : ResourceCollection, IChildList<HeroResource>
{
    // The hero resource in slot index, read as the original reads the list, without a range check.
    // AcceptsResource admits only a HeroResource, so the cast never fails.
    public new HeroResource this[int index] => GetChild<HeroResource>(index);

    protected sealed override bool AcceptsResource(EngineResource resource) => resource is HeroResource;

    int IChildSink<HeroResource>.AddChild(HeroResource child) => AddChild(child);

    // Hero.PAS:2360
    public HeroResourceList(CustomNode? owner) : base(owner) => SetControlStyle(ControlStyles.SaveLoad | ControlStyles.FixedChild | ControlStyles.ArrayMode);

    public CatalogKey KeyOf(HeroResource resource)
    {
        int slot = FindChildIndex(resource);
        if (!ReferenceEquals(resource.Owner, this) || slot < 0)
        {
            throw new InvalidOperationException("A hero resource must have its place in the hero catalog before its key is read.");
        }

        List<(int Position, string DerivedName)> earlierRows = [];
        for (int index = 0; index < slot; index++)
        {
            if (this[index] is { } earlier)
            {
                earlierRows.Add((index, CatalogName.ForHeroResource(earlier)));
            }
        }

        string name = CatalogName.ForRow(CatalogMaps.Heroes, position: slot, derivedName: CatalogName.ForHeroResource(resource), earlierRows: earlierRows);
        return new(CatalogKey.BaseModId, Name: name);
    }

    // Hero.PAS:2363
    public HeroResource? GetHeroResource(int index) => index >= 0 && index < Count ? this[index] : null;

    // Hero.PAS:2369
    public DelphiStringList CreateHeroResourceStrings(HeroTypes heroTypes)
    {
        DelphiStringList list = [];
        for (int i = 0, last = Count - 1; i <= last; i++)
        {
            HeroResource resource = this[i];
            if (resource is not null && (GetEngine().User.Contains(EngineUsers.Designer) || !resource.Hidden) && heroTypes.Contains(resource.HeroType.ToFlag()))
            {
                _ = list.AddObject(resource.Name, item: IntToObject(i));
            }
        }

        return list;
    }

    // Hero.PAS:2382
    public int Find(int race, HeroType heroType)
        => ((IReadOnlyList<HeroResource>)this).FindIndex((race, heroType), match: static (sought, resource) =>
            resource is not null && sought.race == resource.Race && sought.heroType == resource.HeroType);

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => ((IEnumerable<HeroResource>)this).GetEnumerator();
}
