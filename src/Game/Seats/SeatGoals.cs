using System.Globalization;
using System.Text.Json.Serialization;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;

namespace Aow.Game.Seats;

/// <summary>What a group does day after day until the seat ends it.</summary>
public enum SeatGoalKind
{
    /// <summary>Goes to a town or a holding of somebody else and takes it, with a fight when one is there.</summary>
    [JsonStringEnumMemberName("take")]
    Take,

    /// <summary>Goes to a place and stays.</summary>
    [JsonStringEnumMemberName("hold")]
    Hold,

    /// <summary>Goes to the nearest edge of the unknown land, and then to the next one.</summary>
    [JsonStringEnumMemberName("explore")]
    Explore,
}

/// <summary>The goal of a journey.</summary>
/// <param name="AgreedCount">How many units the last view that the seat answered showed in the place. More than that is a question to the seat.</param>
/// <param name="StoppedDay">The last day on which the goal kept the turn open. It does that once a day.</param>
/// <param name="HeldBy">What held the group up last, or null. The same one on <see cref="SeatGoals.LongestStop"/> days in a row ends the goal.</param>
/// <param name="HeldDay">The last day on which it did.</param>
/// <param name="HeldCount">On how many days in a row.</param>
/// <param name="Prey">What the units attack at this moment, for a game that a save interrupted.</param>
public sealed record SeatGoal(SeatGoalKind Kind, int AgreedCount = 0, int? StoppedDay = null, SeatPrey? Prey = null, SeatStopKind? HeldBy = null, int? HeldDay = null, int HeldCount = 0)
{
    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatGoal does not support identity hashing on the game thread (issue 417).");
}

/// <summary>A goal that is over, for the next view. It stays in the record until the seat answered a view that says it.</summary>
/// <param name="IsWaiting">Whether the end of the turn waits once, so that the seat can give the group something else to do.</param>
public sealed record SeatEndedGoal(string Group, string Goal, string Reason, bool IsWaiting)
{
    /// <summary>The line of the view and of the receipt.</summary>
    internal string Text => string.Format(CultureInfo.InvariantCulture, format: SeatText.GoalEnded, arg0: Goal, arg1: Group, arg2: Reason);

    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatEndedGoal does not support identity hashing on the game thread (issue 417).");
}

/// <summary>
/// A goal that ended for a reason that does not go away by waiting. The same goal for these units, or for some of
/// them, is refused on that day while the reason holds.
/// </summary>
/// <param name="Target">The target, with the owner that it had at the end of the goal.</param>
/// <param name="Stop">The kind of the reason, a permanent one.</param>
public sealed record SeatClosedGoal(SeatGroup Group, SeatGoalKind Kind, SeatTarget Target, SeatStopKind Stop, string Reason, int Day)
{
    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatClosedGoal does not support identity hashing on the game thread (issue 417).");
}

/// <summary>Gives a group a goal. Nobody moves for the order itself: each end of a turn works on the goal.</summary>
/// <param name="unitCount">The count of the units that the view showed in the place.</param>
/// <param name="takesIceRisk">Whether a day of the way can end on magic ice that melts under the units.</param>
internal sealed class SeatGoalOffer(string handle, string subject, SeatGoalKind goal, SeatTarget target, int unitCount, IReadOnlyList<SeatUnit> units, bool takesIceRisk = false) : SeatOffer(handle)
{
    public override IReadOnlyList<SeatUnit> Units => units;

    public override string Subject => subject;

    public SeatGoalKind Goal => goal;

    public SeatTarget Target => target;

    public int UnitCount => unitCount;

    public bool TakesIceRisk => takesIceRisk;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.GoalDescription, string.Join(", ", values: units.Select(static unit => unit.Name)), SeatGoals.WordOf(goal), target.Name);

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => SeatUnits.Find(scout.Map, seat: scout.Seat, units: units) is not { Sprite.Army: var army, Units: var selection }
            ? SeatText.UnitsAreGone
            : scout.FindClosedGoal(goal, target: target, units: units) is { } closed
            ? Format(SeatText.GoalIsClosed, closed.Reason)
            : takesIceRisk || goal == SeatGoalKind.Explore ? null : SeatIceRules.ProblemOf(scout, army: army, group: selection, units: units, target: target, entersTarget: goal == SeatGoalKind.Take);

    // The turn already waited once for another order when this goal ended. A program that gives it again loses no day.
    internal override bool HoldsTurn(SeatScout scout, IReadOnlyList<SeatUnit> units) => scout.FindClosedGoal(goal, target: target, units: units) is null;

    internal override SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units)
    {
        scout.TakeUnits(units);
        scout.Keep(new SeatJourney { Group = new SeatGroup(units), Target = target, Place = scout.FindUnits(units)!.Value, KnownArmies = scout.KnownArmies(), Goal = new SeatGoal(goal, AgreedCount: unitCount), TakesIceRisk = takesIceRisk });
        return SeatProgress.Done(SeatText.GoalStands);
    }

    internal override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => scout.FindJourney(units)?.Goal?.Kind == goal ? SeatProgress.Done(SeatText.GoalStands) : null;
}

/// <summary>Works on the goals of the groups while a turn ends.</summary>
internal static class SeatGoals
{
    /// <summary>A goal ends when the same reason holds it up on this many days in a row.</summary>
    public const int LongestStop = 3;

    /// <summary>The word of a goal in a handle and in the text.</summary>
    public static string WordOf(SeatGoalKind kind) => kind switch
    {
        SeatGoalKind.Take => "take",
        SeatGoalKind.Hold => "hold",
        SeatGoalKind.Explore => "explore",
        _ => throw new InvalidOperationException($"{kind} is no goal."),
    };

    /// <summary>
    /// The goal after the seat answered a view. The view showed who owns the place and how many are in it. What an order
    /// of the same reply finds out later is a question to the seat again.
    /// </summary>
    public static SeatJourney Agree(SeatScout scout, SeatJourney journey) => journey with
    {
        Target = scout.FindSite(journey.Target.Site) is { } site ? journey.Target with { IsOwnerKnown = site.IsOwnerKnown, Owner = site.Owner } : journey.Target,
        Goal = journey.Goal! with { AgreedCount = CountInside(scout, target: journey.Target) },
    };

    /// <summary>The goal at the start of the end of a turn. A stop that the seat knows is over.</summary>
    public static SeatJourney Renew(SeatJourney journey) => journey with
    {
        StopReason = null,
        StopContact = null,
        StopEnd = "",
        IsStopShown = false,
        IsStopReported = false,
        WalkedDay = null,
        ArrivalDay = null,
    };

    /// <summary>The goal as the view names it.</summary>
    public static string NameOf(SeatJourney journey)
        => journey.Goal!.Kind is var kind && kind == SeatGoalKind.Explore ? WordOf(kind) : $"{WordOf(kind)} {journey.Target.Name}";

    /// <summary>Finds the order that the group of a goal needs next, or stops or ends the goal when it has no next step.</summary>
    public static SeatErrand? Plan(SeatScout scout, SeatJourney journey)
    {
        SeatGoal goal = journey.Goal!;
        if (goal.Prey is { } prey)
        {
            return new SeatAssault(scout, prey: prey, journey: journey);
        }

        if (goal.Kind == SeatGoalKind.Explore && !journey.IsUnderWay)
        {
            SeatLand land = new(scout);
            if (SeatUnits.Find(scout.Map, seat: scout.Seat, units: journey.Group.Units) is not { Sprite.Army: var army, Units: var units })
            {
                Stop(scout, journey: journey, stop: new SeatStop(SeatStopKind.UnitsApart, Text: SeatText.UnitsAreApart));
                return null;
            }

            SeatWalker walker = SeatWalker.Of(army, units: units);
            SeatWayEnd edge = new(field => field != army.Location && land.IsFree(field) && land.IsEdgeOfKnownLand(field), entries: []);
            if (land.FindWay(army.Location, walker: walker, end: edge) is not { Route.Steps: [.., var last] })
            {
                Stop(scout, journey: journey, stop: land.HasWay(army.Location, walker: walker, isGoal: field => field != army.Location && land.IsEdgeOfKnownLand(field))
                    ? new SeatStop(SeatStopKind.WayBlocked, Text: SeatText.WayIsBlocked)
                    : new SeatStop(SeatStopKind.NothingToExplore, Text: SeatText.NothingToExplore));
                return null;
            }

            journey = journey with { Target = EdgeOf(last.Place), ArrivalDay = null };
            scout.Keep(journey);
        }

        return new SeatTravel(scout, journey: journey);
    }

    /// <summary>Goes on with a goal whose group arrived, or ends the goal that is reached.</summary>
    public static void Arrive(SeatScout scout, SeatJourney journey)
    {
        SeatGoal goal = journey.Goal!;
        if ((FindEnd(scout, journey: journey) ?? FindStop(scout, journey: journey)) is { } stop)
        {
            Stop(scout, journey: journey, stop: stop);
            return;
        }

        switch (goal.Kind)
        {
            case SeatGoalKind.Hold:
                scout.Keep(journey with { IsUnderWay = false });
                return;
            case SeatGoalKind.Explore:
                // The next edge is a way of the same day when the units can still walk.
                scout.Keep(journey with { IsUnderWay = false, WalkedDay = null });
                return;
            case SeatGoalKind.Take:
                break;
            default:
                throw new InvalidOperationException($"{goal.Kind} is no goal.");
        }

        if (scout.FindSite(journey.Target.Site) is not { } site || !SeatLand.IsClosed(site, seat: scout.Seat.Index))
        {
            scout.EndGoal(journey, reason: SeatText.GoalReached, isWaiting: false);
            return;
        }

        SeatContact? contact = scout.Contacts.FirstOrDefault(contact => contact.IsSeen && site.Fields.Contains(contact.Place));
        MapCoordinate near = site.Fields.OrderBy(field => SeatScout.Distance(field, second: journey.Place)).First();
        SeatPrey prey = contact is null
            ? new SeatPrey(journey.Target.Name, Place: near, Contact: null, Site: site.Number, UnitCount: 0, AfterEvent: scout.NewestEvent)
            : new SeatPrey(SeatView.Line($"E{contact.Number}"), Place: contact.Place, Contact: contact.Number, Site: null, UnitCount: contact.Units.Count, AfterEvent: scout.NewestEvent);
        scout.Keep(journey with { IsUnderWay = false, WalkedDay = null, Goal = goal with { Prey = prey } });
    }

    /// <summary>
    /// Holds a goal up. A reason that does not go away ends it, and so does one that is the same on
    /// <see cref="LongestStop"/> days in a row. Another one keeps the turn open once a day, and the goal rests then.
    /// Units without the movement for an attack only wait for the next day.
    /// </summary>
    public static void Stop(SeatScout scout, SeatJourney journey, SeatStop stop)
    {
        int day = scout.Map.Day;
        SeatGoal goal = Count(journey.Goal! with { Prey = null }, kind: stop.Kind, day: day);
        if (stop.Kind.IsPermanent)
        {
            scout.EndGoal(journey, reason: stop.Text, isWaiting: true);
            scout.CloseGoal(journey, stop: stop);
        }
        else if (goal.HeldBy == stop.Kind && goal.HeldCount >= LongestStop)
        {
            scout.EndGoal(journey, reason: string.Format(CultureInfo.InvariantCulture, format: SeatText.StopIsOld, arg0: stop.Text, arg1: LongestStop), isWaiting: true);
        }
        else if (stop.Kind == SeatStopKind.Movement || goal.StoppedDay == day)
        {
            scout.Keep(journey with { IsUnderWay = false, WalkedDay = day, Goal = goal });
        }
        else
        {
            scout.Keep(journey with { IsUnderWay = false, StopReason = stop.Text, StopContact = stop.Contact, StopEnd = "", IsStopShown = false, IsStopReported = false, Goal = goal with { StoppedDay = day } });
        }
    }

    /// <summary>Whether the reason that ended the goal is still there for these units. The rest of the game can take it away on the same day.</summary>
    public static bool IsStillClosed(SeatScout scout, SeatClosedGoal closed, IReadOnlyList<SeatUnit> units)
    {
        SeatSite? site = scout.FindSite(closed.Target.Site);
        return closed.Stop switch
        {
            SeatStopKind.PlaceGone => site is null or { IsRazed: true },
            SeatStopKind.Treaty => site is not null && (IsProtected(site.Owner) || scout.Contacts.Any(contact => contact.IsSeen && site.Fields.Contains(contact.Place) && IsProtected(contact.Player))),
            SeatStopKind.Wall => site is { HasWalls: true } && site.Owner == closed.Target.Owner && !(scout.SeesEmpty(site) && GetInside(site)),
            SeatStopKind.NoWay or SeatStopKind.NothingToExplore => !HasWay(site?.Fields ?? [closed.Target.Place]),
            SeatStopKind.Other or SeatStopKind.EnemyNear or SeatStopKind.UnitsApart or SeatStopKind.WayBlocked or SeatStopKind.WayLonger or SeatStopKind.NewOwner or SeatStopKind.PreyGone
                or SeatStopKind.Stronger or SeatStopKind.Ice or SeatStopKind.BattleWithoutWinner or SeatStopKind.Movement or _ => throw new InvalidOperationException($"{closed.Stop} ends no goal at once."),
        };

        bool GetInside(SeatSite town)
            => SeatUnits.Find(scout.Map, seat: scout.Seat, units: units) is { Sprite.Army.Units: var all, Units: var selection } && scout.FindWallOutlook(town, units: [.. all.Where(selection.Contains)]) is { HasBattle: true };

        bool IsProtected(int? player) => player is { } owner && owner != scout.Seat.Index && !scout.IsHostile(owner);

        // The units need a way beside the place, and one of its fields that they can enter.
        bool HasWay(IReadOnlyList<MapCoordinate> ends)
        {
            if (SeatUnits.Find(scout.Map, seat: scout.Seat, units: units) is not { Sprite.Army: var army, Units: var selection })
            {
                return false;
            }

            SeatLand land = new(scout);
            SeatWalker walker = SeatWalker.Of(army, units: selection);
            return land.HasWay(army.Location, walker: walker, isGoal: field => closed.Kind == SeatGoalKind.Explore
                ? field != army.Location && land.IsEdgeOfKnownLand(field)
                : ends.Any(end => SeatScout.Distance(end, second: field) <= 1 && land.EntryCost(walker, field: end) != MovePoints.Impassable));
        }
    }

    // The first reason of a day counts. The seat already knows it when the turn ends again on the same day.
    private static SeatGoal Count(SeatGoal goal, SeatStopKind kind, int day)
        => kind.IsQuestion || goal.HeldDay == day
            ? goal
            : goal with { HeldBy = kind, HeldDay = day, HeldCount = goal.HeldBy == kind && goal.HeldDay == day - 1 ? goal.HeldCount + 1 : 1 };

    /// <summary>Why there is nothing to take for the goal anymore, or null: the place is razed, or the seat does not fight the one who owns it.</summary>
    public static SeatStop? FindEnd(SeatScout scout, SeatJourney journey)
        => journey.Goal?.Kind != SeatGoalKind.Take || scout.FindSite(journey.Target.Site) is not { } site
            ? null
            : site.IsRazed
            ? new SeatStop(SeatStopKind.PlaceGone, Text: SeatText.PlaceIsRazed)
            : site.Owner is { } owner && owner != scout.Seat.Index && !scout.IsHostile(owner) ? new SeatStop(SeatStopKind.Treaty, Text: SeatText.TargetHasTreaty) : null;

    /// <summary>Why the way to the place does not go on, or null: more units are in it than the seat saw.</summary>
    public static SeatStop? FindStop(SeatScout scout, SeatJourney journey)
        => journey.Goal!.Kind == SeatGoalKind.Take && CountInside(scout, target: journey.Target) is var count && count > journey.Goal.AgreedCount
            ? new SeatStop(SeatStopKind.Stronger, Text: string.Format(CultureInfo.InvariantCulture, format: SeatText.GarrisonGrew, arg0: count))
            : null;

    private static SeatTarget EdgeOf(MapCoordinate place) => new($"the unknown land at {SeatView.PlaceText(place)}", Place: place);

    /// <summary>How many units the seat sees in the place.</summary>
    public static int CountInside(SeatScout scout, SeatTarget target)
        => scout.FindSite(target.Site) is { } site ? scout.Contacts.Where(contact => contact.IsSeen && site.Fields.Contains(contact.Place)).Sum(static contact => contact.Units.Count) : 0;
}
