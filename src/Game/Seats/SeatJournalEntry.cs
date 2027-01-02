using System.Text.Json.Serialization;

namespace Aow.Game.Seats;

/// <summary>
/// One entry of the journal of a seat (deviations.md section 363). The entries stand in the order in which they
/// happened. A save, a replay and a report after the game read the same journal. An order names its units by their
/// permanent ids, because a handle is valid in one view only.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "entry")]
[JsonDerivedType(typeof(Started), typeDiscriminator: "start")]
[JsonDerivedType(typeof(Requested), typeDiscriminator: "request")]
[JsonDerivedType(typeof(Refused), typeDiscriminator: "refusal")]
[JsonDerivedType(typeof(Replied), typeDiscriminator: "reply")]
[JsonDerivedType(typeof(Receipt), typeDiscriminator: "receipt")]
[JsonDerivedType(typeof(Dropped), typeDiscriminator: "drop")]
public abstract record SeatJournalEntry
{
    private SeatJournalEntry()
    {
    }

    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatJournalEntry does not support identity hashing on the game thread (issue 417).");

    /// <summary>The play of a new game started, or the play of a loaded one went on.</summary>
    /// <param name="LastDay">The day after which the match ends with a score, or null for a match without a limit.</param>
    public sealed record Started(int Play, int Seat, int Day, bool IsLoaded, int? LastDay = null) : SeatJournalEntry;

    /// <summary>The seat had to decide. An open request of a save is asked again after the load, with the same decision number.</summary>
    public sealed record Requested(string Request, int Decision, int Day, IReadOnlyList<string> View) : SeatJournalEntry;

    /// <summary>A reply did not fit, and nothing of it ran. The request is the open one, or null without one.</summary>
    /// <param name="Usage">What the program paid for it, or null when it does not say.</param>
    /// <param name="IsUnused">Whether it was not for the open request: it came too late, twice or for another game.</param>
    public sealed record Refused(string? Request, string Reason, SeatUsage? Usage = null, bool IsUnused = false) : SeatJournalEntry;

    /// <summary>The orders for a request: those of the other program, or the default of the game when no usable reply came.</summary>
    /// <param name="Usage">What the program paid for it, or null when it does not say.</param>
    /// <param name="Notes">What the seat wrote down for its next views, or null.</param>
    public sealed record Replied(string Request, bool IsDefault, string Why, IReadOnlyList<PlannedOrder> Orders, SeatUsage? Usage = null, string? Notes = null) : SeatJournalEntry;

    /// <summary>An order of the reply changed its state. An order that starts a second time was interrupted by a save before it did anything.</summary>
    public sealed record Receipt(string Request, string Offer, SeatOrderState State, string? Reason) : SeatJournalEntry;

    /// <summary>The request closed before all of its orders ran.</summary>
    public sealed record Dropped(string Request, string Reason) : SeatJournalEntry;

    /// <summary>An order with everything that it needs to run without its view.</summary>
    public sealed class PlannedOrder
    {
        public required SeatOffer Offer { get; init; }

        public IReadOnlyList<SeatUnit> Units { get; init; } = [];
    }
}
