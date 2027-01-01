using System.Text.Json;
using System.Text.Json.Serialization;
using Aow.Game.Session;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;

namespace Aow.Game.Seats;

/// <summary>What the program of a seat paid for its model, as it says itself in a reply. The game only adds it up.</summary>
/// <param name="Calls">The calls of the model for this reply.</param>
/// <param name="Cost">The price in dollars.</param>
public sealed record SeatUsage(int Calls = 0, long InputTokens = 0, long OutputTokens = 0, decimal Cost = 0)
{
    public static SeatUsage Sum(IEnumerable<SeatUsage> usages)
        => usages.Aggregate(new SeatUsage(), func: static (sum, usage) => new SeatUsage(sum.Calls + usage.Calls, InputTokens: sum.InputTokens + usage.InputTokens, OutputTokens: sum.OutputTokens + usage.OutputTokens, Cost: sum.Cost + usage.Cost));

    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatUsage does not support identity hashing on the game thread (issue 417).");
}

/// <summary>How the match ended for the seat.</summary>
public enum SeatOutcome
{
    /// <summary>The run stopped before the match was over.</summary>
    [JsonStringEnumMemberName("open")]
    Open,

    [JsonStringEnumMemberName("victory")]
    Victory,

    [JsonStringEnumMemberName("defeat")]
    Defeat,

    [JsonStringEnumMemberName("surrender")]
    Surrender,

    /// <summary>The last day of the match is over, and nobody won.</summary>
    [JsonStringEnumMemberName("limit")]
    Limit,
}

/// <summary>What one player has at the end.</summary>
/// <param name="State">The word of the game: None for a player who still plays, Won or Lost.</param>
/// <param name="UnitValue">What the units of the player cost in gold.</param>
public sealed record SeatStanding(int Player, string Name, GameOverStatus State, int Towns, int OtherSites, int Units, int UnitValue, int Gold, int Mana)
{
    internal static SeatStanding Of(Player player) => new(
        PlayerIdExtensions.ToOriginal(player.PlayerIndex),
        Name: player.GetName(),
        State: player.GameOverStatus,
        Towns: SitesOf(player).Count(static site => site is City { IsRazed: false }),
        OtherSites: SitesOf(player).Count(static site => site is not City && !site.IsRazed),
        Units: player.Armies.Sum(static army => army.Units.Count),
        UnitValue: player.Armies.Sum(static army => army.Units.Sum(static troop => troop.GetObtainValue())),
        Gold: player.Gems,
        Mana: player.MagicControl.Mana);

    private static IEnumerable<PlayerStructure> SitesOf(Player player) => Enumerable.Range(0, count: player.Structures.Count).Select(index => player.Structures[index]);

    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatStanding does not support identity hashing on the game thread (issue 417).");
}

/// <summary>
/// The result of a match for the seat, for the file that the host writes at its end. It reads the whole map, so
/// nothing of it goes to the program while the match runs.
/// </summary>
public sealed class SeatResult
{
    public const string FormatName = "openaow-seat-result-1";

    public string Format { get; init; } = FormatName;

    public required int Seat { get; init; }

    public required SeatOutcome Outcome { get; init; }

    /// <summary>
    /// 1 for a victory and 0 for a defeat or a surrender. A match without an end gives the mean of two shares of the
    /// seat among the players who still play: its towns and the value of its units.
    /// </summary>
    public required double Score { get; init; }

    public required int Day { get; init; }

    /// <summary>The last day of the match, or null without a limit.</summary>
    public int? LastDay { get; init; }

    /// <summary>The views that the seat got.</summary>
    public required int Decisions { get; init; }

    /// <summary>The replies that the game took, without the ones that it gave itself.</summary>
    public required int Replies { get; init; }

    /// <summary>The replies to an open request that did not fit.</summary>
    public required int RefusedReplies { get; init; }

    /// <summary>The replies that were for no open request: too late, a second one, or for another game.</summary>
    public required int UnusedReplies { get; init; }

    /// <summary>How often the game ended the turn itself because no usable reply came.</summary>
    public required int DefaultReplies { get; init; }

    /// <summary>How many orders ended in each state.</summary>
    public required IReadOnlyDictionary<SeatOrderState, int> Orders { get; init; }

    /// <summary>What the replies cost that the game took. The whole cost of the match is the sum of the three.</summary>
    public required SeatUsage Usage { get; init; }

    public required SeatUsage RefusedUsage { get; init; }

    public required SeatUsage UnusedUsage { get; init; }

    /// <summary>Every player who took part, the seat included.</summary>
    public required IReadOnlyList<SeatStanding> Players { get; init; }

    internal static SeatResult Of(StrategicMap map, PlayerId seat, SeatOutcome outcome, int? lastDay, IReadOnlyList<SeatJournalEntry> journal)
    {
        SeatStanding[] players = [.. Enumerable.Range(1, count: map.Players.Count - 1).Select(map.Players.FindPlayer).OfType<Player>().Where(static player => player.PlayerType is not (PlayerType.Independent or PlayerType.Free)).Select(SeatStanding.Of)];
        SeatJournalEntry.Replied[] replies = [.. journal.OfType<SeatJournalEntry.Replied>()];
        SeatJournalEntry.Refused[] refusals = [.. journal.OfType<SeatJournalEntry.Refused>()];
        return new SeatResult
        {
            Seat = seat.Index,
            Outcome = outcome,
            Score = outcome switch
            {
                SeatOutcome.Victory => 1,
                SeatOutcome.Defeat or SeatOutcome.Surrender => 0,
                SeatOutcome.Limit or SeatOutcome.Open or _ => ShareOf(seat, players: [.. players.Where(static player => player.State == GameOverStatus.None)]),
            },
            Day = map.Day,
            LastDay = lastDay,
            Decisions = journal.OfType<SeatJournalEntry.Requested>().Select(static request => request.Decision).DefaultIfEmpty().Max(),
            Replies = replies.Count(static reply => !reply.IsDefault),
            RefusedReplies = refusals.Count(static refusal => !refusal.IsUnused),
            UnusedReplies = refusals.Count(static refusal => refusal.IsUnused),
            DefaultReplies = replies.Count(static reply => reply.IsDefault),
            Orders = new SortedDictionary<SeatOrderState, int>(journal.OfType<SeatJournalEntry.Receipt>().Where(static receipt => receipt.State is not (SeatOrderState.Accepted or SeatOrderState.Running))
                .CountBy(static receipt => receipt.State).ToDictionary()),
            Usage = SeatUsage.Sum(replies.Select(static reply => reply.Usage).OfType<SeatUsage>()),
            RefusedUsage = SeatUsage.Sum(refusals.Where(static refusal => !refusal.IsUnused).Select(static refusal => refusal.Usage).OfType<SeatUsage>()),
            UnusedUsage = SeatUsage.Sum(refusals.Where(static refusal => refusal.IsUnused).Select(static refusal => refusal.Usage).OfType<SeatUsage>()),
            Players = players,
        };
    }

    public string ToJson() => $"{JsonSerializer.Serialize(this, options: SeatJson.Options)}\n";

    private static double ShareOf(PlayerId seat, IReadOnlyList<SeatStanding> players)
    {
        return Math.Round((Share(static player => player.Towns) + Share(static player => player.UnitValue)) / 2, digits: 3);

        double Share(Func<SeatStanding, int> valueOf)
            => players.Sum(valueOf) is var total && total == 0 ? 0 : (double)players.Where(player => player.Player == seat.Index).Sum(valueOf) / total;
    }
}
