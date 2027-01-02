using Aow.Game.Events;
using Aow.Game.Session;

namespace Aow.Game.Seats;

/// <summary>The proposals of other players that wait for the yes or the no of the seat, with the facts of the window.</summary>
internal static class SeatProposals
{
    public static bool IsOpen(DiplomaticActionEventLog log, PlayerId? seat)
        => log.ActionOrNull is { Reaction: DiplomaticActionReaction.None } action && action.Target == seat && action.Proposal.View == ProposalView.Offer;

    /// <summary>Whether the entry is what came of an offer of the seat.</summary>
    public static bool IsAnswer(EventLog log, PlayerId seat)
        => log is DiplomaticActionEventLog { ActionOrNull: { } action } && action is { Reaction: not DiplomaticActionReaction.None } && action.Source == seat && action.Proposal.View == ProposalView.Offer;

    public static DiplomaticAction? Find(SeatScout scout, int proposal) => OpenTo(scout).FirstOrDefault(log => log.Id == proposal)?.Action;

    public static void Read(SeatScout scout, List<string> lines, List<SeatOffer> offers)
    {
        foreach (DiplomaticActionEventLog log in OpenTo(scout))
        {
            DiplomaticAction action = log.Action;
            (_, int gold, int mana) = action.Proposal.ToFields();
            string subject = SeatView.Line($"D{log.Id}"), sender = scout.NameOf(PlayerIdExtensions.ToOriginal(action.Source)), title = log.GetText();
            string gift = $"{(gold == 0 ? "" : SeatView.Line($", gives {gold} gold"))}{(mana == 0 ? "" : SeatView.Line($", gives {mana} mana"))}";
            string words = string.Join(' ', values: action.Proposal.Message.Where(static line => line.Length != 0));
            lines.Add($"{subject}.yes, {subject}.no {sender} ({scout.RelationTo(PlayerIdExtensions.ToOriginal(action.Source))}): {title}{gift}{(words.Length == 0 ? "" : $". They say: {words}")}");
            offers.Add(new SeatAnswerOffer($"{subject}.yes", subject: subject, proposal: log.Id, sender: sender, title: title, isYes: true));
            offers.Add(new SeatAnswerOffer($"{subject}.no", subject: subject, proposal: log.Id, sender: sender, title: title, isYes: false));
        }
    }

    // The source takes a proposal back at its next turn (DiplomaticAction.StartTurnAfterChildren), so an old one is over.
    private static IEnumerable<DiplomaticActionEventLog> OpenTo(SeatScout scout)
    {
        EventLogbook logbook = scout.Player.EventLogbook;
        return Enumerable.Range(0, count: logbook.Count).Select(index => logbook[index]).OfType<DiplomaticActionEventLog>()
            .Where(log => IsOpen(log, seat: scout.Seat) && scout.Map.Players[log.Action.Source].Status == PlayerStatus.Playing);
    }
}

/// <summary>The yes or the no to a proposal of another player.</summary>
internal sealed class SeatAnswerOffer(string handle, string subject, int proposal, string sender, string title, bool isYes) : SeatOffer(handle)
{
    public override string Subject => subject;

    public int Proposal => proposal;

    public string Sender => sender;

    public string Title => title;

    public bool IsYes => isYes;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(isYes ? SeatText.YesDescription : SeatText.NoDescription, sender, title);

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units) => SeatProposals.Find(scout, proposal: proposal) is null ? SeatText.ProposalIsOver : null;

    internal override SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units)
    {
        DiplomaticAction action = SeatProposals.Find(scout, proposal: proposal)!;
        return Started((isYes ? action.Accept() : action.Reject()).IsAllowed);
    }

    internal override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units) => Ended(SeatProposals.Find(scout, proposal: proposal) is null);
}
