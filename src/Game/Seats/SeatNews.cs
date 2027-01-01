using Aow.Game.Combat;
using Aow.Game.Events;
using Aow.Game.Session;
using Aow.Game.World.Map;

namespace Aow.Game.Seats;

/// <summary>
/// What the game told one seat, in the words of the event list that the player opens. An entry that the list leaves
/// out is not here, and the players and the place are the ones that the list shows with the entry.
/// </summary>
/// <param name="Text">The line of the view, or null without news.</param>
/// <param name="NewestEvent">The newest event at this moment, or null when the list is empty.</param>
/// <param name="UntoldEvents">The events that the line has no room for.</param>
/// <param name="EndedGoalCount">How many goals ended until this moment. The view has a line for each of them.</param>
internal sealed record SeatNews(string? Text, int? NewestEvent, IReadOnlyList<int> UntoldEvents, int EndedGoalCount)
{
    private const int LongestList = 12;
    private const int LongestNameList = 12;

    /// <summary>An event that no answered view showed is no news anymore after this many days.</summary>
    private const int NewsDays = 3;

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
    public static int? FindNewestEvent(Player player) => EventsOf(player).Max(static log => (int?)log.Id);

    /// <summary>
    /// The new names of own armies and the events that no answered view showed yet. The first view tells the events
    /// since yesterday. An event without room in the line comes in a later view.
    /// </summary>
    public static SeatNews Read(SeatScout scout)
    {
        (int Id, string Text)[] news = [.. EventsOf(scout.Player)
            .Where(log => log.Visible && (scout.ToldEvent is { } told
                ? log.Day >= scout.Map.Day - NewsDays && (log.Id > told || scout.UntoldEvents.Contains(log.Id))
                : log.Day >= scout.Map.Day - 1))
            .Select(log => (log.Id, News: NewsOf(scout, log: log)))
            .Where(static entry => entry.News is not null)
            .OrderBy(static entry => entry.News!.Value.Rank)
            .ThenBy(static entry => entry.Id)
            .Select(static entry => (entry.Id, entry.News!.Value.Text))];
        string[] names = [.. NewNames(scout)];
        if (names.Length > LongestNameList)
        {
            names = [.. names[..LongestNameList], SeatView.Line($"{names.Length - LongestNameList} more armies have a new name")];
        }

        int[] untoldEvents = [.. news.Skip(LongestList).Select(static entry => entry.Id).Order()];
        string? text = news.Length + names.Length == 0
            ? null
            : SeatView.Line($"{SeatText.NewsTitle}{string.Join("; ", values: names.Concat(news.Take(LongestList).Select(static entry => entry.Text)))}{(untoldEvents.Length == 0 ? "" : SeatView.Line($"; {untoldEvents.Length} more in the next view"))}.");
        return new SeatNews(text, NewestEvent: FindNewestEvent(scout.Player), UntoldEvents: untoldEvents, EndedGoalCount: scout.EndedGoals.Count);
    }

    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatNews does not support identity hashing on the game thread (issue 417).");

    // An army has the name of its oldest unit. Another unit gives the name when that one fell or the army joined another.
    private static IEnumerable<string> NewNames(SeatScout scout)
        => from told in scout.ToldArmies
           let armies = scout.Player.Armies.Select(SeatGroup.Of).ToArray()
           where !Array.Exists(armies, army => army.Number == told.Number)
           let successor = armies.Where(army => army.CountShared(told) != 0).OrderByDescending(army => army.CountShared(told)).ThenBy(static army => army.Number).FirstOrDefault()
           where successor is not null
           select $"{told.Name} is now {successor.Name}";

    /// <summary>Why units of the seat lost hit points outside of a battle since the newest order started, or null when none did.</summary>
    public static string? HarmOfOrder(SeatScout scout)
    {
        string[] harms = [.. EventsOf(scout.Player).OfType<ArmyEventLog>()
            .Where(log => log.Id > scout.OrderEvent && log.ArmyView.Player == scout.Seat)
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
