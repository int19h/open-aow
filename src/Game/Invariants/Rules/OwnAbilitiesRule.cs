using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;

namespace Aow.Game.Invariants.Rules;

/// <summary>
/// Each ability of an ability owner is the object that the game pack registers. An ability of another
/// pack answers with the values of that pack. The rule reads the troops, the heroes and leaders outside
/// of the unit registry, the items, the resources, and the system libraries and the player libraries.
/// That is every ability of every owner, so it runs with the turn-end rules.
/// </summary>
public sealed class OwnAbilitiesRule : InvariantRule
{
    public override string Name => "own-abilities";

    public override IEnumerable<InvariantViolation> Check(InvariantWorld world)
    {
        if (world.GamePack is not GamePack pack)
        {
            yield break;
        }

        foreach ((string kind, int id, object subject, AbilityOwner owner) in Owners(world, pack: pack))
        {
            foreach (Ability ability in owner.OwnAbilities)
            {
                if (!ReferenceEquals(ability, objB: pack.AbilityControl.FindAbility(ability.AbilityId)))
                {
                    yield return Violation(world, key: $"{kind}{id}:a{ability.AbilityId.Value}", subject: subject, message: $"has the ability {ability.AbilityId}, and its pack registers another object there");
                }
            }
        }
    }

    // Every live owner once. The kind and the id name it in the key of a violation.
    private static IEnumerable<(string Kind, int Id, object Subject, AbilityOwner Owner)> Owners(InvariantWorld world, GamePack pack)
    {
        KeyedReferenceSet<int, AbilityOwner> seenTroops = new();
        KeyedReferenceSet<int, AbilityOwner> seenItems = new();
        foreach (Troop? troop in world.UnitControl?.Units ?? [])
        {
            if (troop is { IsDisposed: false } && seenTroops.Add(troop.UnitId, value: troop))
            {
                yield return ("u", troop.UnitId, troop, troop);
            }
        }

        for (int i = 0; i < (world.ItemControl?.GetCount() ?? 0); i++)
        {
            Item item = world.ItemControl![i];
            if (!item.IsDisposed && seenItems.Add(item.ItemId, value: item))
            {
                yield return ("i", item.ItemId, item, item);
            }
        }

        foreach ((string kind, int id, Hero hero) in Heroes(world, pack: pack))
        {
            if (hero.IsDisposed)
            {
                continue;
            }

            if (seenTroops.Add(hero.UnitId, value: hero))
            {
                yield return (kind, id, hero, hero);
            }

            // The item registry holds the items of a hero in play. The items of a leader in the setup are in no registry.
            for (int i = 0; i < hero.HeroItems.Items.Count; i++)
            {
                if (hero.HeroItems.Items[i] is Item { IsDisposed: false } worn && seenItems.Add(worn.ItemId, value: worn))
                {
                    yield return ($"{kind}{id}:worn", i, worn, worn);
                }
            }

            for (int i = 0; i < hero.Inventory.Items.Count; i++)
            {
                if (hero.Inventory.Items[i] is Item { IsDisposed: false } carried && seenItems.Add(carried.ItemId, value: carried))
                {
                    yield return ($"{kind}{id}:bag", i, carried, carried);
                }
            }
        }

        foreach (ItemLibrary library in ItemLibrariesOf(pack))
        {
            // Two libraries share one id space. A player library key carries the library name.
            // A system library key stays the id alone.
            string kind = ReferenceEquals(library, pack.ItemLibraries.SystemLibrary)
                ? "library-item"
                : $"library-item:{library.Name}";
            ItemCollection libraryItems = library.Items;
            for (int i = 0; i < libraryItems.Count; i++)
            {
                if (libraryItems[i] is Item { IsDisposed: false } item)
                {
                    yield return (kind, item.LibraryId?.Value ?? LibraryId.NoneValue, item, item);
                }
            }
        }

        for (int i = 0; i < pack.UnitResources.Count; i++)
        {
            if (pack.UnitResources.GetUnitResourceOrNull(i) is UnitResource resource)
            {
                yield return ("unit-resource-none", i, resource, resource.Abilities[(int)Unit.Rank.None]);
                yield return ("unit-resource-silver", i, resource, resource.Abilities[(int)Unit.Rank.Silver]);
                yield return ("unit-resource-gold", i, resource, resource.Abilities[(int)Unit.Rank.Gold]);
            }
        }

        for (int i = 0; i < pack.HeroResources.Count; i++)
        {
            if (pack.HeroResources.GetHeroResource(i) is HeroResource resource)
            {
                yield return ("hero-resource", i, resource, resource.Abilities);
            }
        }
    }

    // The heroes and leaders that a registry, a player or the library holds. One hero can come more than once.
    private static IEnumerable<(string Kind, int Id, Hero Hero)> Heroes(InvariantWorld world, GamePack pack)
    {
        for (int i = 0; i < (world.HeroControl?.GetCount() ?? 0); i++)
        {
            if (world.HeroControl!.GetRawChild(i) is Hero hero)
            {
                yield return ("h", hero.UnitId, hero);
            }
        }

        for (int slot = 0; slot < world.Players.Count; slot++)
        {
            Player player = world.Players[slot];
            for (int i = 0; i < player.Heroes.GetCount(); i++)
            {
                if (player.Heroes.GetChild(i) is Hero hero)
                {
                    yield return ("h", hero.UnitId, hero);
                }
            }

            if (player.Leader is Leader leader)
            {
                yield return ("leader", slot, leader);
            }

            yield return ("leader-setup", slot, player.LeaderSetup);
        }

        foreach (HeroLibrary library in HeroLibrariesOf(pack))
        {
            // Two libraries share one id space. A player library key carries the library name.
            // A system library key stays the id alone.
            string kind = ReferenceEquals(library, pack.HeroLibraries.SystemLibrary)
                ? "library-hero"
                : $"library-hero:{library.LibraryName}";
            HeroCollection libraryHeroes = library.Heroes;
            for (int i = 0; i < libraryHeroes.Count; i++)
            {
                if (libraryHeroes[i] is Hero hero)
                {
                    yield return (kind, hero.LibraryId?.Value ?? LibraryId.NoneValue, hero);
                }
            }
        }
    }

    // The system library is its own object until a load adds it as the first child. A later child is a player library.
    private static IEnumerable<ItemLibrary> ItemLibrariesOf(GamePack pack)
    {
        ItemLibrary systemLibrary = pack.ItemLibraries.SystemLibrary;
        yield return systemLibrary;
        for (int i = 0; i < pack.ItemLibraries.GetCount(); i++)
        {
            ItemLibrary library = pack.ItemLibraries[i];
            if (!ReferenceEquals(library, systemLibrary))
            {
                yield return library;
            }
        }
    }

    private static IEnumerable<HeroLibrary> HeroLibrariesOf(GamePack pack)
    {
        HeroLibrary systemLibrary = pack.HeroLibraries.SystemLibrary;
        yield return systemLibrary;
        for (int i = 0; i < pack.HeroLibraries.GetCount(); i++)
        {
            HeroLibrary library = pack.HeroLibraries[i];
            if (!ReferenceEquals(library, systemLibrary))
            {
                yield return library;
            }
        }
    }
}
