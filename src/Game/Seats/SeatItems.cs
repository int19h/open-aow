using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Rtl;

namespace Aow.Game.Seats;

/// <summary>An item bag on the ground that the seat saw.</summary>
/// <param name="SeenDay">The day of the last look at the field.</param>
/// <param name="Items">What lies in it, or null while no army of the seat stood there. The screen shows the content only to such an army.</param>
public sealed record SeatBag(int Number, MapCoordinate Place, int SeenDay, bool IsSeen, IReadOnlyList<SeatUnit>? Items)
{
    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatBag does not support identity hashing on the game thread (issue 417).");
}

/// <summary>Hands the items of a field to the heroes of a group, one after the other.</summary>
internal sealed class SeatItems(SeatScout scout, MapCoordinate place, IReadOnlyList<SeatUnit> units)
{
    private readonly SeatGroup _group = new(units);
    private readonly HashSet<int> _takenItems = [];

    /// <summary>Whether no hero has a place for anything that is left.</summary>
    public bool IsOver => FindNext() is null;

    public static int CountFreePlaces(Hero hero)
        => Enum.GetValues<HeroItemPosition>().Count(slot => slot is >= HeroItemPosition.InventorySlot1 and <= HeroItemPosition.InventorySlot8 && hero.Inventory.GetSlot(slot) is null);

    public static IReadOnlyList<SeatUnit> NamesOf(IEnumerable<Item> items) => [.. items.Select(static item => new SeatUnit(item.ItemId, Name: DelphiStrings.Trim(item.OwnerName)))];

    public IReadOnlyList<SeatUnit> OnGround() => NamesOf(ItemsOnGround());

    /// <summary>Gives the command for the next item.</summary>
    /// <returns>Whether the game took one.</returns>
    public bool TakeNext()
    {
        while (FindNext() is (var hero, var item, var position))
        {
            _ = _takenItems.Add(item.ItemId);
            if (hero.PlaceItem(item.ItemId, position))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Who has each of the items now.</summary>
    public string HoldersText(IReadOnlyList<SeatUnit> items) => string.Join(", ", values: items.Select(item => $"{item.Name} ({HolderOf(item)})"));

    private string HolderOf(SeatUnit item) => Heroes().FirstOrDefault(hero => scout.Map.ItemControl.FindItem(item.Id)?.Owner is { } owner && (owner == hero.HeroItems || owner == hero.Inventory))?.GetName() ?? SeatText.ItemStays;

    private IEnumerable<Hero> Heroes()
        => scout.Player.Armies.Where(army => army.Location == place).SelectMany(static army => army.Units.OfType<Hero>()).Where(hero => _group.Includes(new SeatUnit(hero.UnitId, Name: "")));

    private IEnumerable<Item> ItemsOnGround()
        => scout.Map.MapContainer.GetField(place.X, place.Y, place.MapLevel).FindOwnedChild<ItemHexSprite>(ItemHexSprite.ClassId)?.Items.OfType<Item>() ?? [];

    // The first item that a hero of the group has a place for: where the hero wears it, otherwise in the inventory. It
    // is the rule by which the game itself hands an item to a hero (Hero.PAS:1831).
    private (Hero Hero, Item Item, HeroItemPosition Position)? FindNext()
    {
        foreach (Item item in ItemsOnGround().Where(item => !_takenItems.Contains(item.ItemId)))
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
}

/// <summary>Lets the heroes of an army pick up the items on its field.</summary>
internal sealed class SeatPickOffer(string handle, string subject, MapCoordinate place, IReadOnlyList<SeatUnit> units) : SeatErrandOffer(handle)
{
    public override IReadOnlyList<SeatUnit> Units => units;

    public override string Subject => subject;

    public MapCoordinate Place => place;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.TakeDescription, place.X, place.Y);

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => scout.FindUnits(units) is not { } field
            ? SeatText.UnitsAreGone
            : field != place
            ? SeatText.NotAtThePlace
            : new SeatItems(scout, place: place, units: units) is var items && items.OnGround().Count == 0
            ? SeatText.NothingFound
            : items.IsOver ? SeatText.NoRoomForItems : null;

    internal override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => new SeatItems(scout, place: place, units: units) is { IsOver: true } items && scout.Find is { } find ? SeatProgress.Done(Format(SeatText.ItemsTaken, items.HoldersText(find.Items))) : null;

    private protected override SeatErrand CreateErrand(SeatScout scout, IReadOnlyList<SeatUnit> units, bool isResumed) => new SeatPickup(scout, place: place, units: units);
}

/// <summary>Gives one command for each item. What lay there at the start is in <see cref="SeatScout.Find"/>, so a save between two commands repeats none of them.</summary>
internal sealed class SeatPickup(SeatScout scout, MapCoordinate place, IReadOnlyList<SeatUnit> units) : SeatErrand(scout)
{
    private readonly SeatItems _items = new(scout, place: place, units: units);

    public override bool CanBreakOff => true;

    public override SeatProgress Next()
    {
        Scout.Find ??= new SeatFind(place, Items: _items.OnGround(), Prisoners: []);
        return _items.TakeNext() ? SeatProgress.Running() : SeatProgress.Done(Text(SeatText.ItemsTaken, _items.HoldersText(Scout.Find.Items)));
    }
}
