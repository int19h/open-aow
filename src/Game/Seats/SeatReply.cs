using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Aow.Game.Seats;

/// <summary>The state of an order of a reply.</summary>
public enum SeatOrderState
{
    [JsonStringEnumMemberName("accepted")]
    Accepted,

    [JsonStringEnumMemberName("running")]
    Running,

    [JsonStringEnumMemberName("done")]
    Done,

    [JsonStringEnumMemberName("refused")]
    Refused,

    [JsonStringEnumMemberName("stopped")]
    Stopped,

    [JsonStringEnumMemberName("cancelled")]
    Cancelled,
}

/// <summary>What became of one order.</summary>
public sealed record SeatReceipt
{
    public required string Offer { get; init; }

    public required string Order { get; init; }

    public required SeatOrderState State { get; init; }

    public string? Reason { get; init; }

    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatReceipt does not support identity hashing on the game thread (issue 417).");
}

/// <summary>One order of an accepted reply: an offer of the view and the chosen units.</summary>
public sealed class SeatOrder(SeatOffer offer, IReadOnlyList<SeatUnit> units)
{
    public SeatOffer Offer => offer;

    public IReadOnlyList<SeatUnit> Units => units;

    public SeatOrderState State { get; private set; } = SeatOrderState.Accepted;

    public string? Reason { get; private set; }

    public bool HasFailed => State is SeatOrderState.Refused or SeatOrderState.Stopped;

    internal void Set(SeatOrderState state, string? reason = null)
    {
        State = state;
        Reason = reason;
    }

    public SeatReceipt Receipt() => new() { Offer = offer.Handle, Order = offer.Describe(units), State = State, Reason = Reason };
}

/// <summary>A reply that fits its view: the orders in the order in which they run and the reason in one sentence.</summary>
public sealed class SeatReply(string request, string why, IReadOnlyList<SeatOrder> orders, bool isDefault = false, SeatUsage? usage = null, string? notes = null)
{
    public string Request => request;

    /// <summary>Whether the game decided, because no usable reply came. The reason then says why.</summary>
    public bool IsDefault => isDefault;

    public string Why => why;

    public IReadOnlyList<SeatOrder> Orders => orders;

    /// <summary>What the seat writes down for its next views, or null when its old notes stay.</summary>
    public string? Notes => notes;

    /// <summary>What the program paid for it, as it says itself, or null.</summary>
    public SeatUsage? Usage => usage;
}

/// <summary>A reply as the file holds it. Another member than these refuses the reply.</summary>
internal sealed class SeatReplyDocument
{
    public required string Request { get; init; }

    public required IReadOnlyList<Order> Orders { get; init; }

    public required string Why { get; init; }

    /// <summary>What the next views show as the notes of the seat. Left out or empty, the old notes stay.</summary>
    public string? Notes { get; init; }

    /// <summary>What the program paid for this reply, when it says so.</summary>
    public SeatUsage? Usage { get; init; }

    public sealed class Order
    {
        public required string Offer { get; init; }

        /// <summary>The unit numbers of the view. Left out, every unit of the army that an earlier order does not dismiss.</summary>
        public IReadOnlyList<int>? Units { get; init; }

        /// <summary>The numbers of the choices for an offer that has some. A number can stand there twice.</summary>
        public IReadOnlyList<int>? Choices { get; init; }
    }

    /// <summary>
    /// The orders of the view that the reply names, or why the reply is refused. A name that the view does not have stays
    /// in the reply as an order that is refused alone.
    /// </summary>
    public (SeatReply? Reply, string? Refusal) Bind(SeatView view)
    {
        if (Orders.Count == 0)
        {
            return (null, Refusal: SeatText.ReplyHasNoOrders);
        }

        List<SeatOrder> orders = [];
        for (int i = 0; i < Orders.Count; i++)
        {
            if (Orders[i] is not { } order)
            {
                return (null, Refusal: Text(SeatText.UnknownOffer, i + 1, "null"));
            }

            if (orders.Exists(static earlier => earlier.Offer.EndsTurn))
            {
                return (null, Refusal: Text(SeatText.OrdersAfterEnd, i + 1));
            }

            // One wrong name costs this order and not the turn.
            if (view.FindOffer(order.Offer) is not { } offer)
            {
                if (!orders.Exists(earlier => earlier.Offer.Handle == order.Offer))
                {
                    orders.Add(new SeatOrder(new SeatUnknownOffer(order.Offer), units: []));
                }

                continue;
            }

            if (offer.IsAlone && Orders.Count != 1)
            {
                return (null, Refusal: Text(SeatText.OrderIsAlone, i + 1, offer.Handle));
            }

            if (orders.Exists(earlier => earlier.Offer.Handle == offer.Handle))
            {
                return (null, Refusal: Text(SeatText.TwiceOffered, i + 1, offer.Handle));
            }

            if (order.Units is not null && offer.Units.Count == 0)
            {
                return (null, Refusal: Text(SeatText.NoUnitsExpected, i + 1, offer.Handle));
            }

            IReadOnlyList<int> choices = order.Choices ?? [];
            if (choices.Count == 0 != (offer.ChoiceCount == 0) || choices.Any(number => number < 0 || number >= offer.ChoiceCount))
            {
                return (null, Refusal: Text(offer.ChoiceCount == 0 ? SeatText.NoChoicesExpected : SeatText.UnknownChoice, i + 1, offer.Handle, offer.ChoiceCount - 1));
            }

            IReadOnlyList<int> numbers = order.Units ?? [.. Enumerable.Range(0, count: offer.Units.Count).Where(number => !HasLeft(offer.Units[number]))];
            for (int j = 0; j < numbers.Count; j++)
            {
                if (numbers[j] < 0 || numbers[j] >= offer.Units.Count || numbers.Take(j).Contains(numbers[j]))
                {
                    return (null, Refusal: Text(SeatText.UnknownUnit, i + 1, offer.Handle, numbers[j]));
                }
            }

            SeatUnit[] units = [.. numbers.Select(number => offer.Units[number])];
            if (offer.Units.Count != 0 && units.Length == 0)
            {
                return (null, Refusal: Text(SeatText.UnknownUnit, i + 1, offer.Handle, "[]"));
            }

            foreach (SeatUnit unit in units)
            {
                if (HasLeft(unit) || orders.Exists(earlier => earlier.Units.Contains(unit)))
                {
                    return (null, Refusal: Text(SeatText.UnitHasOrder, i + 1, unit.Name));
                }
            }

            orders.Add(new SeatOrder(choices.Count == 0 ? offer : offer.Choose(choices), units: units));
        }

        // A reply that only ends the turn beside its wrong names has nothing to run, and the program tries again.
        return orders.FindIndex(static order => order.Offer is SeatUnknownOffer) is >= 0 and var unknown && orders.TrueForAll(static order => order.Offer is SeatUnknownOffer || order.Offer.EndsTurn)
            ? (null, Refusal: Text(SeatText.UnknownOffer, unknown + 1, orders[unknown].Offer.Handle))
            : (new SeatReply(Request, why: Why, orders: orders, usage: Usage, notes: Notes), Refusal: null);

        bool HasLeft(SeatUnit unit) => orders.Exists(earlier => earlier.Offer.LeavingUnit == unit.Id);
    }

    /// <summary>Reads the text of a reply, or says why it is not one. The usage of a broken reply counts too, as far as it can be read.</summary>
    public static (SeatReplyDocument? Document, string? Refusal, SeatUsage? Usage) Read(string text)
    {
        try
        {
            return JsonSerializer.Deserialize<SeatReplyDocument>(text, options: SeatJson.Options) is { } document
                ? (document, Refusal: null, document.Usage)
                : (null, Refusal: Text(SeatText.ReplyIsBroken, "null"), Usage: null);
        }
        catch (JsonException error)
        {
            return (null, Refusal: Text(SeatText.ReplyIsBroken, error.Message), Usage: FindUsage(text));
        }
    }

    private static SeatUsage? FindUsage(string text)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(text);
            return document.RootElement is { ValueKind: JsonValueKind.Object } root && root.TryGetProperty("usage", out JsonElement usage) ? usage.Deserialize<SeatUsage>(SeatJson.Options) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal static string Text(string format, params object[] arguments) => string.Format(CultureInfo.InvariantCulture, format, args: arguments);
}

/// <summary>What the game tells the program that plays a seat: its state, the open view and the receipts of the last reply.</summary>
public sealed class SeatStatus
{
    public const string FormatName = "openaow-seat-1";

    public string Format { get; init; } = FormatName;

    public required string State { get; init; }

    public required string Text { get; init; }

    public required int Seat { get; init; }

    public required int Day { get; init; }

    /// <summary>The id that a reply repeats. Null while the game takes no reply.</summary>
    public string? Request { get; init; }

    /// <summary>The handles that an order can name, in the order of the view.</summary>
    public IReadOnlyList<string> Offers { get; init; } = [];

    public IReadOnlyList<string> View { get; init; } = [];

    /// <summary>Why the newest reply was refused. Null once a reply is accepted.</summary>
    public string? RefusedReply { get; init; }

    /// <summary>The last accepted reply.</summary>
    public string? LastRequest { get; init; }

    public string? LastWhy { get; init; }

    public IReadOnlyList<SeatReceipt> LastOrders { get; init; } = [];

    public string ToJson() => $"{JsonSerializer.Serialize(this, options: SeatJson.Options)}\n";
}

/// <summary>How the files of a seat hold their values.</summary>
internal static class SeatJson
{
    /// <summary>Names in camel case, and the names of units and cities stay readable.</summary>
    public static JsonSerializerOptions Options { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        Converters = { new JsonStringEnumConverter() },
        WriteIndented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>The same values on one line, for a file with one entry on each line.</summary>
    public static JsonSerializerOptions LineOptions { get; } = new(Options) { WriteIndented = false };
}
