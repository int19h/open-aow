using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Rtl;

namespace Aow.Game.Seats;

/// <summary>What a won search showed: the items on the ground and the prisoners before they joined.</summary>
public sealed record SeatFind(MapCoordinate Place, IReadOnlyList<SeatUnit> Items, IReadOnlyList<SeatUnit> Prisoners)
{
    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatFind does not support identity hashing on the game thread (issue 417).");
}

/// <summary>Searches the place of exploration where an army stands, with a fast battle when somebody guards it.</summary>
internal sealed class SeatSearchOffer(string handle, string subject, MapCoordinate place, string placeName, IReadOnlyList<SeatUnit> units) : SeatErrandOffer(handle)
{
    public override IReadOnlyList<SeatUnit> Units => units;

    public override string Subject => subject;

    public MapCoordinate Place => place;

    public string PlaceName => placeName;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.SearchDescription, placeName, string.Join(", ", values: units.Select(static unit => unit.Name)));

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => scout.FindUnits(units) is not { } field
            ? SeatText.UnitsAreGone
            : field != place
            ? SeatText.NotAtThePlace
            : SeatUnits.FindArmy(scout.Map, location: place)!.Army.Units.Count != units.Count
            ? SeatText.EverybodySearches
            : SeatSearch.FindSite(scout.Map, place: place)?.CanSearch(scout.Seat) != true ? SeatText.NothingToSearch : null;

    internal override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units) => new SeatSearch(scout, place: place, units: units).FindEnd();

    /// <summary>The errand itself frees the prisoners, so their window stays closed in every host.</summary>
    internal override bool Answers(EventLog log) => log is PrisonersJoinEventLog prisoners && prisoners.Location == place;

    private protected override SeatErrand CreateErrand(SeatScout scout, IReadOnlyList<SeatUnit> units, bool isResumed) => new SeatSearch(scout, place: place, units: units);
}

/// <summary>
/// Gives the commands of a player who searches: the search itself, the yes to the prisoners and the pick up of each
/// item. What is done already is read from the game and from <see cref="SeatScout.Find"/>, so a save between two
/// commands repeats none of them.
/// </summary>
internal sealed class SeatSearch(SeatScout scout, MapCoordinate place, IReadOnlyList<SeatUnit> units) : SeatErrand(scout)
{
    private readonly SeatGroup _group = new(units);
    private readonly HashSet<int> _pickedItems = [];
    private bool _hasSearched;
    private bool _hasFreedPrisoners;

    // What lies there after the fight belongs to the search.
    public override bool CanBreakOff => false;

    public static ExplorationSite? FindSite(StrategicMap map, MapCoordinate place) => map.MapContainer.GetField(place.X, place.Y, place.MapLevel).FindNoneTransparentHexSprite<ExplorationSite>();

    public override SeatProgress Next()
    {
        ExplorationSite? site = FindSite(Scout.Map, place: place);
        CombatEventLog? battle = FindBattle();
        if (FindLostEnd(battle) is { } end)
        {
            return end;
        }

        if (battle is null && !_hasSearched && site?.CanSearch(Scout.Seat) == true)
        {
            _hasSearched = true;
            site.AddSearchCommand(CombatType.Fast);
            return SeatProgress.Running();
        }

        Scout.Find ??= new SeatFind(place, Items: [.. ItemsOnGround().Select(static item => new SeatUnit(item.ItemId, Name: DelphiStrings.Trim(item.OwnerName)))], Prisoners: PrisonersOf(site));
        if (!_hasFreedPrisoners && site is Dungeon { Prisoners.Units.Count: not 0 } dungeon)
        {
            _hasFreedPrisoners = true;
            dungeon.AddLiberationCommand(Scout.Seat);
            return SeatProgress.Running();
        }

        if (FindPickup() is (var hero, var item, var position))
        {
            _ = _pickedItems.Add(item.ItemId);
            if (hero.PlaceItem(item.ItemId, position))
            {
                return SeatProgress.Running();
            }
        }

        return WonEnd(Scout.Find, hasFought: battle is not null);
    }

    /// <summary>How the search ended, or null while a command is missing.</summary>
    public SeatProgress? FindEnd()
    {
        CombatEventLog? battle = FindBattle();
        return FindLostEnd(battle) is { } end
            ? end
            : Scout.Find is { } find && PrisonersOf(FindSite(Scout.Map, place: place)).Count == 0 && FindPickup() is null ? WonEnd(find, hasFought: battle is not null) : null;
    }

    private CombatEventLog? FindBattle() => Scout.Battles().LastOrDefault(battle => battle.Id > Scout.OrderEvent && battle.Logbook.FinalData.Location == place);

    private SeatProgress? FindLostEnd(CombatEventLog? battle)
        => battle is null || battle.Logbook.FinalData.CombatResult is (int)CombatResult.Victory or (int)CombatResult.NoDefenders
            ? null
            : Scout.CountAlive(units) == 0 ? SeatProgress.Done(SeatText.BattleLost) : SeatProgress.Stopped(Text(SeatText.SearchWithoutWinner, battle.GetText().TrimEnd('.')));

    private SeatProgress WonEnd(SeatFind find, bool hasFought)
    {
        List<string> parts = [hasFought ? Text(SeatText.BattleWon, Scout.CountAlive(units), units.Count) : SeatText.NobodyGuards];
        if (find.Items.Count != 0)
        {
            parts.Add(Text(SeatText.ItemsFound, string.Join(", ", values: find.Items.Select(item => $"{item.Name} ({HolderOf(item)})"))));
        }

        if (find.Prisoners.Count != 0)
        {
            parts.Add(Text(SeatText.PrisonersJoin, string.Join(", ", values: find.Prisoners.Select(static unit => unit.Name))));
        }

        if (find.Items.Count + find.Prisoners.Count == 0)
        {
            parts.Add(SeatText.NothingFound);
        }

        return SeatProgress.Done(string.Join(' ', values: parts));
    }

    private string HolderOf(SeatUnit item) => Heroes().FirstOrDefault(hero => Scout.Map.ItemControl.FindItem(item.Id)?.Owner is { } owner && (owner == hero.HeroItems || owner == hero.Inventory))?.GetName() ?? SeatText.ItemStays;

    private IEnumerable<Hero> Heroes()
        => Scout.Player.Armies.Where(army => army.Location == place).SelectMany(static army => army.Units.OfType<Hero>()).Where(hero => _group.Includes(new SeatUnit(hero.UnitId, Name: "")));

    private IEnumerable<Item> ItemsOnGround()
        => Scout.Map.MapContainer.GetField(place.X, place.Y, place.MapLevel).FindOwnedChild<ItemHexSprite>(ItemHexSprite.ClassId)?.Items.OfType<Item>() ?? [];

    // The first item that a hero of the group has a place for: where the hero wears it, otherwise in the inventory. It
    // is the rule by which the game itself hands an item to a hero (Hero.PAS:1831).
    private (Hero Hero, Item Item, HeroItemPosition Position)? FindPickup()
    {
        foreach (Item item in ItemsOnGround().Where(item => !_pickedItems.Contains(item.ItemId)))
        {
            foreach (Hero hero in Heroes())
            {
                if (hero.FindFreePosition(item) is { } position)
                {
                    return (hero, item, position);
                }
            }
        }

        return null;
    }

    private static IReadOnlyList<SeatUnit> PrisonersOf(ExplorationSite? site) => site is Dungeon dungeon ? [.. dungeon.Prisoners.Units.Select(static troop => new SeatUnit(troop.UnitId, Name: troop.GetName()))] : [];
}
