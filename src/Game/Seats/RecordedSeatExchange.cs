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
    private string? _openRequest;
    private string? _unread;
    private int _playCount;

    public RecordedSeatExchange(IReadOnlyList<SeatJournalEntry> journal)
    {
        Seat = journal.OfType<SeatJournalEntry.Started>().FirstOrDefault()?.Seat ?? throw new InvalidDataException(SeatText.NoRecordedSeat);
        foreach (SeatJournalEntry entry in journal)
        {
            switch (entry)
            {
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

    public string? SilenceReason { get; private set; }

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
                new SeatReplyDocument { Request = request, Why = reply.Why, Orders = [.. reply.Orders.Select(ToOrder)] },
                options: SeatJson.Options);
        }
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
    };

    // The number of the play differs between a run with a load in the middle and a run without one.
    private static string DecisionOf(string request) => string.Concat(request.SkipWhile(static character => character != '-'));

    private static string Text(string format, string request) => string.Format(CultureInfo.InvariantCulture, format, arg0: request);
}
