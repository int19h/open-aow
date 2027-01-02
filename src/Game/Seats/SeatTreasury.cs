using System.Globalization;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.World.Structures;

namespace Aow.Game.Seats;

/// <summary>What a view says about the gold: how long it pays the upkeep, and which units to dismiss when it does not last.</summary>
internal static class SeatTreasury
{
    /// <summary>A seat reads how long its gold lasts when it is not longer than this many days.</summary>
    private const int LongestPay = 15;

    private const int LongestDismissList = 3;

    /// <summary>The upkeep is near the income when less than one part of this many stays.</summary>
    private const int NearShare = 5;

    // The game takes the income and the upkeep at the start of the next turn (PlayerControl.CreditGoldAndMorale). A player
    // sees the morale of his units in their panels.
    public static string Read(SeatScout scout, List<SeatOffer> offers)
    {
        Player player = scout.Player;
        int loss = player.Upkeep - player.Income;
        if (loss <= 0 || player.Gems / loss > LongestPay)
        {
            // The units that the seat builds now cost their upkeep from the day on which they are ready.
            int nextLoss = loss + UpkeepUnderWay(player);
            return loss > 0
                ? string.Format(CultureInfo.InvariantCulture, format: SeatText.UpkeepIsAbove, arg0: loss)
                : -nextLoss * NearShare >= player.Income || player.Upkeep == 0
                ? ""
                : $"{string.Format(CultureInfo.InvariantCulture, format: SeatText.UpkeepIsNear, arg0: -loss)}{(nextLoss == loss ? "" : string.Format(CultureInfo.InvariantCulture, format: SeatText.UpkeepIsNearer, arg0: -nextLoss))}.";
        }

        string warning = player.Gems < loss ? SeatText.GoldIsShort : string.Format(CultureInfo.InvariantCulture, format: SeatText.GoldLasts, arg0: player.Gems / loss);
        List<string> choices = [];
        foreach (Troop troop in Dismissable(scout).Take(LongestDismissList))
        {
            string subject = SeatGroup.Of(troop.ArmyOwner!).Name, handle = SeatView.Line($"{subject}.dismiss.U{troop.UnitId}");
            choices.Add(SeatView.Line($"{handle} {troop.GetName()} saves {troop.GetUpkeep()}"));
            offers.Add(new SeatDismissOffer(handle, subject: subject, unit: troop.UnitId, unitName: troop.GetName()));
        }

        return choices.Count == 0 ? warning : $"{warning} {string.Format(CultureInfo.InvariantCulture, format: SeatText.DismissNote, arg0: string.Join("; ", values: choices))}";
    }

    private static int UpkeepUnderWay(Player player)
        => Enumerable.Range(0, count: player.Structures.Count).Select(index => SeatWorkOffer.ProductionOf(player.Structures[index])).OfType<ProductionControl>()
            .Sum(static production => production.Queue.Select(static item => item.Order).OfType<ProduceUnit>().Sum(order => production.UnitProductionGoldUpkeep(order.Index)));

    /// <summary>The unit that the seat can dismiss now, or null.</summary>
    public static Troop? FindUnit(SeatScout scout, int unit)
        => SeatSpells.FindUnit(scout, unit: unit) is { } troop && troop is not Hero && troop.CanDisband().IsAllowed ? troop : null;

    /// <summary>Whether nobody else is in the army. Such a unit stays, because it holds a place or explores.</summary>
    public static bool IsLast(Troop troop) => troop.ArmyOwner is not { Units.Count: > 1 };

    // The units that fight least for their gold come first.
    private static IEnumerable<Troop> Dismissable(SeatScout scout)
        => scout.Player.Armies.Where(static army => army.FindArmyHexSprite() is not null).SelectMany(static army => army.Units)
            .Where(troop => !IsLast(troop) && troop.GetUpkeep() > 0 && FindUnit(scout, unit: troop.UnitId) is not null)
            .OrderBy(static troop => (double)troop.GetHitPoints() * troop.GetAttack() / troop.GetUpkeep()).ThenBy(static troop => troop.UnitId);
}

/// <summary>Sends one own unit away. It costs nothing from the next day on, and it does not come back.</summary>
internal sealed class SeatDismissOffer(string handle, string subject, int unit, string unitName) : SeatOffer(handle)
{
    public override string Subject => subject;

    public int Unit => unit;

    public string UnitName => unitName;

    public override int? LeavingUnit => unit;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.DismissDescription, unitName);

    // An earlier order of the reply can leave this unit alone.
    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => SeatTreasury.FindUnit(scout, unit: unit) is not { } troop ? SeatText.UnitStays : SeatTreasury.IsLast(troop) ? SeatText.LastUnitStays : null;

    internal override SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units)
    {
        scout.TakeUnits([new SeatUnit(unit, Name: unitName)]);
        return Started(SeatTreasury.FindUnit(scout, unit: unit)!.Disband());
    }

    internal override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => SeatSpells.FindUnit(scout, unit: unit) is null ? SeatProgress.Done(Format(SeatText.UpkeepNow, scout.Player.Income, scout.Player.Upkeep)) : null;
}
