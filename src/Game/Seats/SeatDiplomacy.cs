using System.Collections.Immutable;
using Aow.Game.AI;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;

namespace Aow.Game.Seats;

/// <summary>What the seat can start with another player in the diplomacy window.</summary>
internal enum SeatOverture
{
    Peace,
    Alliance,

    /// <summary>Gold or mana for nothing.</summary>
    Gift,
    War,

    /// <summary>The end of an alliance. Peace follows.</summary>
    Break,
}

/// <summary>An offer between the seat and another player, and what came of it.</summary>
/// <param name="Player">The number of the other player.</param>
/// <param name="IsOwn">Whether the seat made the offer.</param>
/// <param name="Day">The day on which it was sent.</param>
public sealed record SeatProposal(int Player, bool IsOwn, int Kind, int Gold, int Mana, int Day, DiplomaticActionReaction Answer)
{
    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatProposal does not support identity hashing on the game thread (issue 417).");
}

/// <summary>
/// The other players whom the seat met, with what the diplomacy window shows of them, and what the seat can offer them.
/// A seat makes one offer to a player each day at most. After a refusal it waits until the rules of a computer player
/// (<see cref="OfferPeace.AnswerAI"/>, <see cref="AIPlayerControl.CanProposeAlliance"/>) can give another answer.
/// </summary>
internal static class SeatDiplomacy
{
    /// <summary>A view tells the offers of this many days, and the record keeps them as long.</summary>
    public const int LongestMemory = 10;

    private const int LongestProposalList = 3;

    private static readonly ImmutableArray<int> s_gifts = [100, 200, 350];

    /// <param name="hasFacts">Whether a line has the facts of the window and the offers with a gift. Without them it has the relation and the plain offers.</param>
    public static void Read(SeatScout scout, bool hasFacts, List<string> lines, List<SeatOffer> offers)
    {
        foreach (Player player in Known(scout))
        {
            int index = PlayerIdExtensions.ToOriginal(player.PlayerIndex);
            string subject = SeatView.Line($"L{index}"), name = scout.NameOf(index);
            if (!hasFacts)
            {
                SeatOvertureOffer[] plainForms =
                [
                    .. Enum.GetValues<SeatOverture>().Where(overture => overture != SeatOverture.Gift && IsPossible(scout, other: player, overture: overture) && FindProblem(scout, other: player, overture: overture) is null)
                        .Select(overture => FormsOf(scout, subject: subject, player: index, name: name, overture: overture).First()),
                ];
                offers.AddRange(plainForms);
                lines.Add(string.Join(' ', values: [$"{subject} {name}, {SeatText.RelationName(scout.RelationTo(index)!.Value)}.", .. plainForms.Select(static form => form.Handle)]));
                continue;
            }

            List<string> ways = [], waits = [];
            foreach (SeatOverture overture in Enum.GetValues<SeatOverture>().Where(overture => IsPossible(scout, other: player, overture: overture)))
            {
                if (FindProblem(scout, other: player, overture: overture) is { } problem)
                {
                    waits.Add(problem);
                    continue;
                }

                SeatOvertureOffer[] forms = [.. FormsOf(scout, subject: subject, player: index, name: name, overture: overture)];
                if (forms.Length != 0)
                {
                    offers.AddRange(forms);
                    ways.Add($"{string.Join(", ", values: forms.Select(static form => form.Handle))} {SeatText.OvertureNote(overture)}");
                }
            }

            string facts = string.Join(". ", values: [HeadOf(scout, player: player, name: name), .. OthersOf(scout, player: player), .. ProposalsWith(scout, player: index), .. waits.Distinct()]);
            lines.Add($"{subject} {facts}.{(ways.Count == 0 ? "" : $" {string.Join("; ", values: ways)}")}");
        }
    }

    /// <summary>Why the seat does not offer this now although the window lists it, or null when it can.</summary>
    public static string? FindProblem(SeatScout scout, Player other, SeatOverture overture)
    {
        if (overture is SeatOverture.War or SeatOverture.Break)
        {
            return null;
        }

        int index = PlayerIdExtensions.ToOriginal(other.PlayerIndex), today = scout.Map.Day;
        SeatProposal[] own = [.. ReadProposals(scout).Where(proposal => proposal.IsOwn && proposal.Player == index)];
        if (own.Any(proposal => proposal.Day == today))
        {
            return SeatText.OneOfferEachDay;
        }

        bool isComputer = other.PlayerType.Rules.IsComputerPlayer;
        DiplomaticRelationHistoryList history = scout.Player.DiplomaticRelations.GetHistory(other.PlayerIndex);
        int refusedDay = own.Where(proposal => proposal.Kind == KindOf(overture) && proposal.Answer != DiplomaticActionReaction.Accept).Max(static proposal => (int?)proposal.Day) ?? -LongestMemory;
        switch (overture)
        {
            case SeatOverture.Peace:
                return isComputer && history.GetRelationOnDay(0) == DiplomaticRelation.War
                    ? SeatText.WarNeverEnds
                    : WaitFor(refusedDay + OfferPeace.RejectionCooldownDays + 1, text: SeatText.PeaceWaits);
            case SeatOverture.Alliance:
                // The roll of a computer player changes with every fourth day (ProposeAlliance.AnswerAI).
                int firstDay = isComputer ? Math.Max(AIPlayerControl.AllianceProposalStartDayLimit + 1, val2: history.LastModifiedOnDay + AIPlayerControl.AllianceProposalCooldownDays) : 0;
                return WaitFor(Math.Max(firstDay, val2: refusedDay + ProposeAlliance.DaysOfARoll), text: SeatText.AllianceWaits);
            case SeatOverture.Gift:
            case SeatOverture.War:
            case SeatOverture.Break:
            default:
                return null;
        }

        string? WaitFor(int day, string text) => day > today ? SeatView.Line($"{text} {day}") : null;
    }

    /// <summary>Whether the diplomacy window has the action for this player now. The seat has met him then, and he still plays.</summary>
    public static bool IsPossible(SeatScout scout, Player other, SeatOverture overture)
    {
        if (!IsKnown(scout, other: other))
        {
            return false;
        }

        DiplomaticActionList actions = new(null) { Holder = scout.Map.Engine };
        _ = scout.Player.ListDiplomaticActions(other.PlayerIndex, actions: actions);
        int kind = KindOf(overture);
        return Enumerable.Range(0, count: actions.Count).Any(index => actions[index].Proposal.ToFields().Kind == kind)
            || (overture is SeatOverture.Peace or SeatOverture.Alliance && scout.Player.DiplomaticActionAlreadySend(kind, target: other.PlayerIndex, other: null) && IsOpenFor(scout.RelationTo(PlayerIdExtensions.ToOriginal(other.PlayerIndex)), overture: overture));
    }

    public static Player? FindKnown(SeatScout scout, int player)
        => Known(scout).FirstOrDefault(known => PlayerIdExtensions.ToOriginal(known.PlayerIndex) == player);

    /// <summary>
    /// Every offer between the seat and another player that the record or an event list still has, the oldest first. The
    /// seat sent it or got it, and it got the answer or gave it, so nothing here is hidden from it.
    /// </summary>
    public static IReadOnlyList<SeatProposal> ReadProposals(SeatScout scout)
    {
        List<SeatProposal> proposals = [.. scout.Proposals];
        for (int i = 1; i < scout.Map.Players.Count; i++)
        {
            EventLogbook logbook = scout.Map.Players[i].EventLogbook;
            for (int j = 0; j < logbook.Count; j++)
            {
                if (logbook[j] is not DiplomaticActionEventLog { ActionOrNull: { } action } || action.Proposal.View != ProposalView.Offer || (action.Source != scout.Seat && action.Target != scout.Seat))
                {
                    continue;
                }

                bool isOwn = action.Source == scout.Seat;
                (byte kind, int gold, int mana) = action.Proposal.ToFields();
                SeatProposal proposal = new(PlayerIdExtensions.ToOriginal(isOwn ? action.Target : action.Source), IsOwn: isOwn, Kind: kind, Gold: gold, Mana: mana, Day: action.Day, Answer: action.Reaction);
                int known = proposals.FindIndex(known => (known.Player, known.IsOwn, known.Kind, known.Day) == (proposal.Player, proposal.IsOwn, proposal.Kind, proposal.Day));
                if (known < 0)
                {
                    proposals.Add(proposal);
                }
                else if (proposal.Answer != DiplomaticActionReaction.None)
                {
                    proposals[known] = proposal;
                }
            }
        }

        return [.. proposals.Where(proposal => scout.Map.Day - proposal.Day <= LongestMemory)
            .OrderBy(static proposal => proposal.Day).ThenBy(static proposal => proposal.Player).ThenBy(static proposal => proposal.IsOwn).ThenBy(static proposal => proposal.Kind)];
    }

    public static DiplomaticProposal ProposalOf(SeatOverture overture, int gold, int mana) => overture switch
    {
        SeatOverture.Peace => new OfferPeace(gold, Mana: mana),
        SeatOverture.Alliance => new ProposeAlliance(gold, Mana: mana),
        SeatOverture.Gift => new MakeTribute(gold, Mana: mana),
        SeatOverture.War => new DeclareWar(),
        SeatOverture.Break => new BreakAlliance(),
        _ => throw new ArgumentOutOfRangeException(nameof(overture)),
    };

    private static int KindOf(SeatOverture overture) => ProposalOf(overture, gold: 0, mana: 0).ToFields().Kind;

    private static bool IsOpenFor(DiplomaticRelation? relation, SeatOverture overture)
        => overture == SeatOverture.Peace ? relation is DiplomaticRelation.War or DiplomaticRelation.Unknown : relation == DiplomaticRelation.Peace;

    private static IEnumerable<Player> Known(SeatScout scout)
        => Enumerable.Range(1, count: scout.Map.Players.Count - 1).Select(index => scout.Map.Players[index]).Where(player => IsKnown(scout, other: player));

    private static bool IsKnown(SeatScout scout, Player other)
        => other.PlayerIndex != scout.Seat && other.Status == PlayerStatus.Playing && scout.Player.GetFirstDaySeen(other.PlayerIndex) is not null;

    // A plain offer first, then the ones with gold or mana that the seat has.
    private static IEnumerable<SeatOvertureOffer> FormsOf(SeatScout scout, string subject, int player, string name, SeatOverture overture)
    {
        string word = SeatText.OvertureWord(overture);
        if (overture != SeatOverture.Gift)
        {
            yield return new SeatOvertureOffer($"{subject}.{word}", subject: subject, player: player, playerName: name, overture: overture, gold: 0, mana: 0);
        }

        // One size is enough for a gift that nobody asks for.
        int count = overture is SeatOverture.War or SeatOverture.Break ? 0 : overture == SeatOverture.Gift ? 1 : s_gifts.Length;
        foreach (int gold in s_gifts.Take(count).Where(gift => gift <= scout.Player.Gems))
        {
            yield return new SeatOvertureOffer(SeatView.Line($"{subject}.{word}.G{gold}"), subject: subject, player: player, playerName: name, overture: overture, gold: gold, mana: 0);
        }

        foreach (int mana in s_gifts.Take(count).Where(gift => gift <= scout.Player.MagicControl.Mana))
        {
            yield return new SeatOvertureOffer(SeatView.Line($"{subject}.{word}.M{mana}"), subject: subject, player: player, playerName: name, overture: overture, gold: 0, mana: mana);
        }
    }

    // The name, the race and the relation, and what the race of the player thinks of the seat.
    private static string HeadOf(SeatScout scout, Player player, string name)
    {
        int race = player.RequiredRace;
        int day = scout.Player.DiplomaticRelations.GetHistory(player.PlayerIndex).LastModifiedOnDay;
        string raceName = AbilityRules.TranslateResourceString(scout.Map.Engine, text: GameTables.RaceNamesPluralTexts[race]);
        string status = AbilityRules.TranslateResourceString(scout.Map.Engine, text: GameTables.StatusTexts[(int)scout.Map.Races.GetRace(race).GetPlayerRelation(scout.Seat)]);
        return SeatView.Line($"{name} of the {raceName}, {SeatText.RelationName(scout.RelationTo(PlayerIdExtensions.ToOriginal(player.PlayerIndex))!.Value)}{(day == 0 ? "" : SeatView.Line($" since day {day}"))}. What the {raceName} think of you: {status}");
    }

    // The window shows the relation of two players when the seat met both and they met each other.
    private static IEnumerable<string> OthersOf(SeatScout scout, Player player)
    {
        string[] relations =
        [
            .. Known(scout).Where(other => other != player && player.GetFirstDaySeen(other.PlayerIndex) is not null)
                .Select(other => (Name: scout.NameOf(PlayerIdExtensions.ToOriginal(other.PlayerIndex)), Relation: scout.Map.Players.GetDiplomaticRelation(player.PlayerIndex, otherPlayer: other.PlayerIndex)))
                .Where(static other => other.Relation != DiplomaticRelation.Unknown)
                .GroupBy(static other => other.Relation, elementSelector: static other => other.Name)
                .Select(static names => $"{SeatText.RelationName(names.Key)} with {string.Join(", ", values: names)}"),
        ];
        return relations.Length == 0 ? [] : [$"Has {string.Join("; ", values: relations)}"];
    }

    private static IEnumerable<string> ProposalsWith(SeatScout scout, int player)
        => ReadProposals(scout).Where(proposal => proposal.Player == player).TakeLast(LongestProposalList).Select(SeatText.ProposalLine);
}

/// <summary>An offer, a gift or a declaration to another player. An offer takes its gold and mana at once, and a refusal gives them back.</summary>
internal sealed class SeatOvertureOffer(string handle, string subject, int player, string playerName, SeatOverture overture, int gold, int mana) : SeatOffer(handle)
{
    public override string Subject => subject;

    public int Player => player;

    public string PlayerName => playerName;

    public SeatOverture Overture => overture;

    public int Gold => gold;

    public int Mana => mana;

    public override string Describe(IReadOnlyList<SeatUnit> units)
        => $"{Format(SeatText.OvertureDescription(overture), playerName)}{SeatText.GiftText(gold, mana: mana)}";

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => SeatDiplomacy.FindKnown(scout, player: player) is not { } other || !SeatDiplomacy.IsPossible(scout, other: other, overture: overture)
            ? SeatText.OvertureIsOver
            : SeatDiplomacy.FindProblem(scout, other: other, overture: overture) is { } problem
            ? $"{problem}."
            : CreateAction(scout)?.CanSend() is { IsAllowed: false } verdict ? verdict.Text ?? SeatText.OvertureIsOver : null;

    internal override SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units) => Started(CreateAction(scout)!.Send().IsAllowed);

    internal override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => overture switch
        {
            SeatOverture.War => Ended(scout.RelationTo(player) == DiplomaticRelation.War),
            SeatOverture.Break => Ended(scout.RelationTo(player) != DiplomaticRelation.Alliance),
            SeatOverture.Peace or SeatOverture.Alliance or SeatOverture.Gift or _ => SeatDiplomacy.ReadProposals(scout).Any(proposal => proposal.IsOwn && proposal.Player == player && proposal.Day == scout.Map.Day) ? SeatProgress.Done(SeatText.AnswerComes) : null,
        };

    private DiplomaticAction? CreateAction(SeatScout scout)
        => scout.Player.CreateDiplomaticAction(SeatDiplomacy.ProposalOf(overture, gold: gold, mana: mana), target: PlayerId.FromInt32(player), other: null);
}
