using System.Globalization;
using System.Text.Json;

namespace Aow.Game.Seats;

/// <summary>
/// Answers each request with the recorded decision of a journal, without another program. A request without a recorded
/// decision ends the run, because the run is then not the recorded one.
/// </summary>
public sealed class RecordedSeatExchange : ISeatExchange
{
    private readonly Dictionary<string, SeatJournalEntry.Replied> _replies = [];
    private readonly HashSet<string> _changedRequests = [];
    private readonly List<SeatJournalEntry.Requested> _requests = [];
    private readonly HashSet<string> _askedRequests = [];
    private string? _openRequest;
    private string? _unread;
    private int _playCount;

    public RecordedSeatExchange(IReadOnlyList<SeatJournalEntry> journal)
    {
        Seat = journal.OfType<SeatJournalEntry.Started>().FirstOrDefault()?.Seat ?? throw new InvalidDataException(SeatText.NoRecordedSeat);
        LastDay = journal.OfType<SeatJournalEntry.Started>().Last().LastDay;
        foreach (SeatJournalEntry entry in journal)
        {
            switch (entry)
            {
                case SeatJournalEntry.Requested request:
                    _requests.Add(request);
                    break;
                case SeatJournalEntry.Replied reply:
                    _replies[DecisionOf(reply.Request)] = reply;
                    break;
                case SeatJournalEntry.Dropped drop:
                    _ = _changedRequests.Add(DecisionOf(drop.Request));
                    break;
                default:
                    break;
            }
        }
    }

    /// <summary>The seat that the journal is about.</summary>
    public int Seat { get; }

    /// <summary>The last day of the recorded match, or null without one.</summary>
    public int? LastDay { get; }

    public string? SilenceReason { get; private set; }

    /// <summary>
    /// Names the first recorded reply that no request asked for, or null when the run asked for all of them. The game
    /// itself ends a day with too many views, and it asks nobody then.
    /// </summary>
    /// <param name="decisionCount">The count of the decisions that the start of the run brought with it.</param>
    /// <param name="endDay">The day on which the run stopped before its decisions, or null when the game ended or the seat was lost.</param>
    public string? FindUnasked(int decisionCount, int? endDay)
        => _requests.Find(request => request.Decision > decisionCount && !(request.Day >= endDay) && _replies.TryGetValue(DecisionOf(request.Request), out SeatJournalEntry.Replied? reply) && !(reply.IsDefault && reply.Why == SeatPlay.FullDayReason) && !_askedRequests.Contains(DecisionOf(request.Request))) is { } unasked
            ? string.Format(CultureInfo.InvariantCulture, format: SeatText.UnaskedReply, arg0: unasked.Request, arg1: unasked.Day)
            : null;

    public int StartPlay(int previousNumber) => _playCount = Math.Max(_playCount, previousNumber) + 1;

    public void Publish(SeatStatus status)
    {
        if (status.Request == _openRequest)
        {
            return;
        }

        _openRequest = status.Request;
        _unread = null;
        SilenceReason = null;
        if (status.Request is not { } request)
        {
            return;
        }

        string decision = DecisionOf(request);
        _ = _askedRequests.Add(decision);
        if (_changedRequests.Contains(decision))
        {
            throw new InvalidOperationException(Text(SeatText.RecordedTurnChanged, request));
        }

        if (!_replies.TryGetValue(decision, out SeatJournalEntry.Replied? reply))
        {
            throw new InvalidOperationException(Text(SeatText.NoRecordedReply, request));
        }

        if (reply.IsDefault)
        {
            SilenceReason = reply.Why;
        }
        else
        {
            _unread = JsonSerializer.Serialize(
                new SeatReplyDocument { Request = request, Why = reply.Why, Usage = reply.Usage, Notes = reply.Notes, Orders = [.. reply.Orders.Select(ToOrder)] },
                options: SeatJson.Options);
        }
    }

    public void SendLast()
    {
    }

    public void Send()
    {
    }

    public bool DropReply() => true;

    public string? TakeReply()
    {
        string? reply = _unread;
        _unread = null;
        return reply;
    }

    private static SeatReplyDocument.Order ToOrder(SeatJournalEntry.PlannedOrder order) => new()
    {
        Offer = order.Offer.Handle,
        Units = order.Units.Count == 0 ? null : [.. order.Units.Select(unit => order.Offer.Units.ToList().IndexOf(unit))],
        Choices = order.Offer is SeatLevelOffer level ? level.Chosen : null,
    };

    // The number of the play differs between a run with a load in the middle and a run without one.
    private static string DecisionOf(string request) => string.Concat(request.SkipWhile(static character => character != '-'));

    private static string Text(string format, string request) => string.Format(CultureInfo.InvariantCulture, format, arg0: request);
}
