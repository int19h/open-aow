using Aow.Rtl;

namespace Aow.Game.Seats;

/// <summary>Every text of the seat orders (deviations.md section 363) for the player, the reader of the view and the status file.</summary>
public static class SeatText
{
    public const string PanelTitle = "Computer player with a model";
    public const string StepButton = "Step";
    public const string PauseButton = "Pause";
    public const string ResumeButton = "Resume";
    public const string TakeOverButton = "Take over";
    public const string ReasonLine = "\"{0}\"";
    public const string OrderLine = "{0}. {1}: {2}";
    public const string OrderLineWithReason = "{0}. {1}: {2}. {3}";
    public const string NoOrders = "No orders yet.";

    public const string Watching = "The game runs, or a window waits for an answer.";
    public const string Waiting = "The game waits for the orders of this seat.";
    public const string Paused = "Paused. Step runs one order, Resume runs them all.";
    public const string Running = "The orders run.";
    public const string TakenOver = "The player plays this seat. Resume gives it back.";
    public const string Over = "This seat plays no more.";
    public const string Unsupported = "The model does not play here.";
    public const string Closed = "The game left this map.";

    public const string NoSuchSeat = "No human player has seat {0} on this map.";
    public const string SeatIsNotLocal = "Seat {0} does not play on this computer.";
    public const string OnlyClassicTurns = "A model plays only classic turns, one player after the other.";
    public const string OnlyLocalGames = "A model does not play in a network or email game.";
    public const string NoTurnTimer = "A model does not play with a turn timer.";
    public const string OtherHumanSeat = "Seat {0} is human too, and nobody plays it in this run.";

    public const string ReplyIsBroken = "The reply is not the expected JSON: {0}";
    public const string ReplyHasNoOrders = "The reply has no orders. Send END to end the turn.";
    public const string ReplyIsStale = "The reply is for request {0}, and the open request is {1}.";
    public const string NoOpenRequest = "none";
    public const string ReplyIsSecond = "Request {0} already has a reply.";
    public const string ReplyIsLate = "The reply for request {0} came too late. The game already went on without it.";
    public const string NoReplyInTime = "No orders came in {0} seconds. The game ends the turn of this seat.";
    public const string NoUsableReply = "{0} replies did not fit. The game ends the turn of this seat.";
    public const string NoRecordedReply = "The recorded decisions have no reply for request {0}. The view of this run is not the recorded one, or the record ends before it.";
    public const string RecordedTurnChanged = "The turn of request {0} has orders that were cancelled, for example by the player. The record does not hold what happened in their place.";
    public const string UnaskedReply = "The record has a reply for request {0} on day {1}, and this run never asked for it. The run is not the recorded one.";
    public const string NoRecordedSeat = "The record names no seat.";
    public const string UnknownOffer = "Order {0}: this view has no offer {1}.";
    public const string TwiceOffered = "Order {0}: {1} is in the reply twice.";
    public const string NoUnitsExpected = "Order {0}: {1} takes no units.";
    public const string UnknownUnit = "Order {0}: {1} has no unit {2}, or it is named twice.";
    public const string UnitHasOrder = "Order {0}: unit {1} already has an order.";
    public const string OrdersAfterEnd = "Order {0} comes after the end of the turn.";

    public const string StoppedByFailure = "An order before it failed.";
    public const string CancelledByPlayer = "The player gave an order.";
    public const string CancelledByTakeOver = "The player took over.";
    public const string CancelledByLeaving = "The player left this game.";
    public const string CancelledByTurn = "The turn ended before it.";
    public const string CityIsGone = "The city is not yours anymore.";
    public const string CityIsBusy = "The city already builds something.";
    public const string UnitIsNotOffered = "The city does not offer this unit anymore.";
    public const string CityRefuses = "The city refuses this unit.";
    public const string UnitsAreGone = "The units are not together in one army anymore.";
    public const string TargetIsHidden = "The target is out of sight.";
    public const string TargetIsTaken = "Somebody holds the target, and a step does not attack or negotiate.";
    public const string TargetIsFull = "The army at the target has no room for the units.";
    public const string NoDirectStep = "These units cannot step there.";
    public const string NotEnoughMovement = "These units do not have enough movement left.";
    public const string OrderHadNoEffect = "The game did not carry out the order.";

    public const string BuildDescription = "Build {0} in {1}";
    public const string StepDescription = "Move {0} to {1},{2}";
    public const string EndDescription = "End the turn";

    // The first lines of each view. They tell the reader what to do and how to answer.
    public const string Goal = "Play one classic turn. Protect your leader. Scout for towns. Avoid blind attacks. Leave a garrison.";
    public const string ReplyForm = "Reply with JSON: {\"request\": \"the request id\", \"orders\": [{\"offer\": \"S0.0\"}, {\"offer\": \"A0.1\", \"units\": [0]}, {\"offer\": \"END\"}], \"why\": \"one sentence\"}.";
    public const string OrderRules = "Orders run in this order. Each offer and each unit has one order at most. A step without units moves the whole army. END ends the turn. Without END a new view follows.";

    public const string LeaderMark = "Leader ";
    public const string Legend = "Offset x,y,level. Army: unit number, Leader for your leader, name/HP/MP. Neighbors clockwise from north, 1 to 6: x,y terrain/overlay, step cost or contact. ? unseen. City: queue and affordable builds, unit gold/upkeep/days. Only lines with an offer such as A0.1 or S0.0 take an order.";

    /// <summary>The word of the panel for the state of an order.</summary>
    public static string StateName(SeatOrderState state) => state switch
    {
        SeatOrderState.Accepted => "planned",
        SeatOrderState.Running => "runs now",
        SeatOrderState.Done => "done",
        SeatOrderState.Refused => "refused",
        SeatOrderState.Stopped => "stopped",
        SeatOrderState.Cancelled => "cancelled",
        _ => throw new ArgumentOutOfRangeException(nameof(state)),
    };

    /// <summary>
    /// A line in the characters that the fonts of the game draw. A model writes any character: the common signs become
    /// their plain forms, and another character outside code page 1252 becomes a question mark.
    /// </summary>
    public static string Readable(string line) => string.Concat(line.Select(Readable));

    // The font itself knows the plain form of the curly quotes, the two dashes and the ellipsis of the code page.
    private static string Readable(char character) => character switch
    {
        '\t' or '\n' or '\r' or '\u00a0' or (>= '\u2000' and <= '\u200a') or '\u202f' or '\u205f' or '\u3000' => " ",
        (>= '\u200b' and <= '\u200d') or '\u2060' or '\ufe0f' or '\ufeff' => "",
        '\u2010' or '\u2011' or '\u2012' or '\u2015' or '\u2212' => "-",
        '\u201a' => ",",
        '\u201b' or '\u2032' => "'",
        '\u201e' or '\u201f' or '\u2033' => "\"",
        '\u2039' => "<",
        '\u203a' => ">",
        '\u2190' => "<-",
        '\u2192' => "->",
        '\u2194' => "<->",
        '\u21d2' => "=>",
        '\u2264' => "<=",
        '\u2265' => ">=",
        // The second half of a character of two units. The first half already is a question mark.
        >= '\udc00' and <= '\udfff' => "",
        >= ' ' when Cp1252.IsMapped(character) => $"{character}",
        _ => "?",
    };
}
