using System.Globalization;
using System.Text.Json.Serialization;
using Aow.Game.World.Map;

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
/// <param name="Prey">What the units attack at this moment, for a game that a save interrupted.</param>
public sealed record SeatGoal(SeatGoalKind Kind, int AgreedCount = 0, int? StoppedDay = null, SeatPrey? Prey = null)
{
    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatGoal does not support identity hashing on the game thread (issue 417).");
}

/// <summary>Gives a group a goal. Nobody moves for the order itself: each end of a turn works on the goal.</summary>
/// <param name="unitCount">The count of the units that the view showed in the place.</param>
internal sealed class SeatGoalOffer(string handle, string subject, SeatGoalKind goal, SeatTarget target, int unitCount, IReadOnlyList<SeatUnit> units) : SeatOffer(handle)
{
    public override IReadOnlyList<SeatUnit> Units => units;

    public override string Subject => subject;

    public SeatGoalKind Goal => goal;

    public SeatTarget Target => target;

    public int UnitCount => unitCount;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.GoalDescription, string.Join(", ", values: units.Select(static unit => unit.Name)), SeatGoals.WordOf(goal), target.Name);

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units) => scout.FindUnits(units) is null ? SeatText.UnitsAreGone : null;

    internal override SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units)
    {
        scout.Drop(units);
        scout.Keep(new SeatJourney { Group = new SeatGroup(units), Target = target, Place = scout.FindUnits(units)!.Value, KnownArmies = scout.KnownArmies(), Goal = new SeatGoal(goal, AgreedCount: unitCount) });
        return SeatProgress.Done(SeatText.GoalStands);
    }

    internal override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => scout.FindJourney(units)?.Goal?.Kind == goal ? SeatProgress.Done(SeatText.GoalStands) : null;
}

/// <summary>Works on the goals of the groups while a turn ends.</summary>
internal static class SeatGoals
{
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
        Target = scout.FindSite(journey.Target.Site) is { } site ? journey.Target with { IsOwnerKnown = site.SeenDay is not null, Owner = site.Owner } : journey.Target,
        Goal = journey.Goal! with { AgreedCount = CountInside(scout, target: journey.Target) },
    };

    /// <summary>The goal at the start of the end of a turn. A stop that the seat knows is over.</summary>
    public static SeatJourney Renew(SeatJourney journey) => journey with
    {
        StopReason = null,
        IsStopShown = false,
        IsStopReported = false,
        WalkedDay = null,
        ArrivalDay = null,
    };

    /// <summary>The order that the group of a goal needs next, or the journey that ends here because the goal has no next step.</summary>
    public static (SeatErrand? Errand, SeatJourney Journey) Plan(SeatScout scout, SeatJourney journey)
    {
        SeatGoal goal = journey.Goal!;
        if (goal.Prey is { } prey)
        {
            return (new SeatAssault(scout, prey: prey, journey: journey), journey);
        }

        if (goal.Kind == SeatGoalKind.Explore && !journey.IsUnderWay)
        {
            SeatLand land = new(scout);
            if (SeatUnits.Find(scout.Map, seat: scout.Seat, units: journey.Group.Units) is not { Sprite.Army: var army, Units: var units })
            {
                return (null, journey with { StopReason = SeatText.UnitsAreApart });
            }

            if (land.FindRoute(army.Location, walker: SeatWalker.Of(army, units: units), isGoal: field => field != army.Location && land.IsFree(field) && land.IsEdgeOfKnownLand(field)) is not { Steps: [.., var last] })
            {
                return (null, Over(journey, reason: SeatText.NothingToExplore));
            }

            journey = journey with { Target = EdgeOf(last.Place), ArrivalDay = null };
        }

        return (new SeatTravel(scout, journey: journey), journey);
    }

    /// <summary>What the goal is after its group arrived.</summary>
    /// <returns>The journey for the record, or null when the goal is reached.</returns>
    public static SeatJourney? Arrive(SeatScout scout, SeatJourney journey)
    {
        SeatGoal goal = journey.Goal!;
        if (FindStop(scout, journey: journey) is { } reason)
        {
            return Stop(journey, reason: reason, day: scout.Map.Day);
        }

        switch (goal.Kind)
        {
            case SeatGoalKind.Hold:
                return Rest(journey);
            case SeatGoalKind.Explore:
                // The next edge is a way of the same day when the units can still walk.
                return journey with { IsUnderWay = false, WalkedDay = null };
            case SeatGoalKind.Take:
                break;
            default:
                throw new InvalidOperationException($"{goal.Kind} is no goal.");
        }

        if (scout.FindSite(journey.Target.Site) is not { } site || !SeatLand.IsClosed(site, seat: scout.Seat.Index))
        {
            return null;
        }

        SeatContact? contact = scout.Contacts.FirstOrDefault(contact => contact.IsSeen && site.Fields.Contains(contact.Place));
        MapCoordinate near = site.Fields.OrderBy(field => SeatScout.Distance(field, second: journey.Place)).First();
        SeatPrey prey = contact is null
            ? new SeatPrey(journey.Target.Name, Place: near, Contact: null, Site: site.Number, UnitCount: 0, AfterEvent: scout.NewestEvent)
            : new SeatPrey(SeatView.Line($"E{contact.Number}"), Place: contact.Place, Contact: contact.Number, Site: null, UnitCount: contact.Units.Count, AfterEvent: scout.NewestEvent);
        return journey with { IsUnderWay = false, WalkedDay = null, Goal = goal with { Prey = prey } };
    }

    /// <summary>A goal that goes on tomorrow.</summary>
    public static SeatJourney Rest(SeatJourney journey) => journey with { IsUnderWay = false, Goal = journey.Goal! with { Prey = null } };

    /// <summary>A goal that keeps the turn open. It does that once a day and rests then.</summary>
    public static SeatJourney Stop(SeatJourney journey, string reason, int day)
        => journey.Goal!.StoppedDay == day
            ? Rest(journey) with { WalkedDay = day }
            : journey with { IsUnderWay = false, StopReason = reason, IsStopShown = false, IsStopReported = false, Goal = journey.Goal with { StoppedDay = day, Prey = null } };

    /// <summary>A goal without a next step ends as a journey that stopped.</summary>
    public static SeatJourney Over(SeatJourney journey, string reason) => journey with { IsUnderWay = false, StopReason = reason, IsStopShown = false, IsStopReported = false, Goal = null };

    /// <summary>Why the way to the place does not go on, or null: another one has it, or more units are in it than the seat saw.</summary>
    public static string? FindStop(SeatScout scout, SeatJourney journey)
        => journey.Goal!.Kind == SeatGoalKind.Take && CountInside(scout, target: journey.Target) is var count && count > journey.Goal.AgreedCount
            ? string.Format(CultureInfo.InvariantCulture, format: SeatText.GarrisonGrew, arg0: count)
            : null;

    private static SeatTarget EdgeOf(MapCoordinate place) => new($"the unknown land at {SeatView.PlaceText(place)}", Place: place);

    /// <summary>How many units the seat sees in the place.</summary>
    public static int CountInside(SeatScout scout, SeatTarget target)
        => scout.FindSite(target.Site) is { } site ? scout.Contacts.Where(contact => contact.IsSeen && site.Fields.Contains(contact.Place)).Sum(static contact => contact.Units.Count) : 0;
}
