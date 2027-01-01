using Aow.Game.Combat;
using Aow.Game.Events;
using Aow.Game.Session;
using Aow.Game.World.Map;

namespace Aow.Game.Seats;

/// <summary>
/// What the game told one seat, in the words of the event list that the player opens. An entry that the list leaves
/// out is not here, and the players and the place are the ones that the list shows with the entry.
/// </summary>
internal static class SeatNews
{
    private const int LongestList = 12;

    /// <summary>What matters most comes first.</summary>
    private enum Rank
    {
        OwnLoss,
        Relation,
        OwnHarm,
        OwnGain,
        OwnWork,
        Others,
    }

    /// <summary>The newest event in the logbook of a player, or null when it holds none.</summary>
    public static int? NewestEvent(Player player) => EventsOf(player).Max(static log => (int?)log.Id);

    /// <summary>The line with the events since the last view, or null without one. The first view tells the events since yesterday.</summary>
    public static string? Read(SeatScout scout)
    {
        string[] news = [.. EventsOf(scout.Player)
            .Where(log => log.Visible && (scout.ToldEvent is { } told ? log.Id > told : log.Day >= scout.Map.Day - 1))
            .Select(log => (log.Id, News: NewsOf(scout, log: log)))
            .Where(static entry => entry.News is not null)
            .OrderBy(static entry => entry.News!.Value.Rank)
            .ThenBy(static entry => entry.Id)
            .Select(static entry => entry.News!.Value.Text)];
        return news.Length == 0
            ? null
            : SeatView.Line($"{SeatText.NewsTitle}{string.Join("; ", values: news.Take(LongestList))}{(news.Length > LongestList ? SeatView.Line($"; and {news.Length - LongestList} more") : "")}.");
    }

    /// <summary>Why units of the seat lost hit points outside of a battle since an event, or null when none did.</summary>
    public static string? HarmSince(SeatScout scout, int after)
    {
        string[] harms = [.. EventsOf(scout.Player).OfType<ArmyEventLog>()
            .Where(log => log.Id > after && log.ArmyView.Player == scout.Seat)
            .OrderBy(static log => log.Id)
            .Select(static log => $"{OwnHarmText(log)}.")];
        return harms.Length == 0 ? null : string.Join(' ', values: harms);
    }

    private static IEnumerable<EventLog> EventsOf(Player player)
        => Enumerable.Range(0, count: player.EventLogbook.Count).Select(index => player.EventLogbook[index]);

    private static (Rank Rank, string Text)? NewsOf(SeatScout scout, EventLog log)
    {
        bool isOwn = log.Player == scout.Seat;
        switch (log)
        {
            case CombatEventLog { Logbook.FinalData: var battle }:
                return NewsOf(scout, battle: battle);
            case DiplomaticActionEventLog { ActionOrNull: { } action }:
                string other = PlayerIdExtensions.ToOriginal(action.OtherPlayer) > 0 && action.OtherPlayer != action.Source && action.OtherPlayer != action.Target ? $" about {NameOf(action.OtherPlayer)}" : "";
                return (action.Source == scout.Seat || action.Target == scout.Seat ? Rank.Relation : Rank.Others, $"{log.GetText()}: {NameOf(action.Source)} to {NameOf(action.Target)}{other}");
            case ArmyEventLog { ArmyView.Player: var owner } harm when owner == scout.Seat:
                return (Rank.OwnHarm, OwnHarmText(harm));
            case ArmyEventLog { ArmyView: var army }:
                // The list shows the line of an army that the seat does not detect, and a model gets no word about one.
                return army.ConcealedForPlayers.Contains(scout.Seat) ? null : (Rank.Others, $"{log.GetText()}: {NameOf(army.Player)}{PlaceOf(army.Location)}");
            case ArmyInfoEventLog { ArmyView: var army, SelectedUnits: var units }:
                return (Rank.OwnHarm, $"{log.GetText()}{PlaceOf(army.Location)}{(units.IsEmpty ? "" : $": {string.Join(", ", values: units.Select(static unit => unit.GetName()))}")}");
            case CityRebellionEventLog rebellion:
                return (Rank.OwnLoss, $"{log.GetText()}{PlaceOf(rebellion.Location)}");
            case HeroEmergeEventLog hero:
                return (Rank.OwnGain, hero.LocationName.Length == 0 ? log.GetText() : $"{log.GetText()} At {hero.LocationName}");
            case CityProductionEventLog or NewDayEventLog:
                return log is NewDayEventLog ? null : (Rank.OwnWork, log.GetText());
            case LocationTextEventLog location:
                return (isOwn ? Rank.OwnGain : Rank.Others, $"{log.GetText()} ({NameOf(location is GlobalEnchantmentEventLog enchantment ? enchantment.EnchantmentPlayer : log.Player)}){PlaceOf(location.Location)}");
            default:
                return log.GetText() is { Length: > 0 } text && text != EventLog.UnnamedText ? (isOwn ? Rank.OwnWork : Rank.Others, text) : null;
        }

        string NameOf(PlayerId? player) => SeatNews.NameOf(scout, player: player);
    }

    // The words of a battle are the ones of its attacker, so the line says who that was and what it means for the seat.
    private static (Rank Rank, string Text) NewsOf(SeatScout scout, CombatData battle)
    {
        PlayerId? attacker = battle.Players.GetPlayers(battle.AttackerPlayer).Player;
        PlayerId? defender = battle.Players.GetPlayers(battle.DefenderPlayer).Player;
        bool isWonByAttacker = battle.CombatResult is (int)CombatResult.Victory or (int)CombatResult.NoDefenders;
        bool isLostByAttacker = battle.CombatResult is (int)CombatResult.Defeat or (int)CombatResult.BothDefeated;
        (Rank rank, bool hasWon, bool hasLost) = defender == scout.Seat
            ? (isWonByAttacker ? Rank.OwnLoss : Rank.OwnHarm, isLostByAttacker, isWonByAttacker)
            : attacker == scout.Seat ? (isWonByAttacker ? Rank.OwnGain : Rank.OwnLoss, isWonByAttacker, isLostByAttacker) : (Rank.Others, false, false);
        string outcome = hasWon ? ", you won" : hasLost ? ", you lost" : "";
        return (rank, $"{battle.Header}: {NameOf(scout, player: attacker)} attacked {NameOf(scout, player: defender)}{PlaceOf(battle.Location)}{outcome}");
    }

    private static string NameOf(SeatScout scout, PlayerId? player) => player == scout.Seat ? SeatText.You : scout.NameOf(PlayerIdExtensions.ToOriginal(player));

    private static string PlaceOf(MapCoordinate place) => place.IsPlaced ? $" at {SeatView.PlaceText(place)}" : "";

    // The view of the army has the hit points from before the harm.
    private static string OwnHarmText(ArmyEventLog log)
    {
        IEnumerable<string> units = log.ArmyView.Units.Select((unit, index) => (Name: unit.GetName(), HitPoints: unit.GetHitPoints(), Damage: index < log.DamageValues.Count ? log.DamageValues[index] : log.DamageValuesDefault))
            .Where(static unit => unit.Damage != 0)
            .Select(static unit => SeatView.Line($"{unit.Name} {(unit.Damage >= unit.HitPoints ? "dead" : SeatView.Line($"-{unit.Damage} HP"))}"));
        return $"{log.GetText()}{PlaceOf(log.ArmyView.Location)}: {string.Join(", ", values: units)}";
    }
}
