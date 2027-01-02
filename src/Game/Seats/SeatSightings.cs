using System.Text.Json.Serialization;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;

namespace Aow.Game.Seats;

/// <summary>
/// Everything that a seat knows about the map from its own sightings, and its orders that last for several days. It
/// is a value without game objects, so a save can hold it as JSON. A new member is not required, so the record of an older
/// save still loads. <see cref="SeatScout"/> makes it and goes on from it.
/// </summary>
public sealed record SeatSightings
{
    /// <summary>The day of the newest observation.</summary>
    public required int Day { get; init; }

    public required int NextSiteNumber { get; init; }

    public required int NextContactNumber { get; init; }

    /// <summary>The newest event of the game at the newest answered view, as the id in the logbook of its player, or null before the first answer.</summary>
    public int? ToldEvent { get; init; }

    /// <summary>The older events that no text showed yet, because a line had no room for them.</summary>
    public IReadOnlyList<int> UntoldEvents { get; init; } = [];

    /// <summary>The own armies as the newest answered view named them. The next view says which of these names changed.</summary>
    public IReadOnlyList<SeatGroup> ToldArmies { get; init; } = [];

    /// <summary>The hit points of the own units at the newest answered view.</summary>
    public IReadOnlyList<SeatHealth> ToldHealth { get; init; } = [];

    /// <summary>The newest event of the game when the newest order started. The battles and the harm after it belong to that order.</summary>
    public int OrderEvent { get; init; }

    /// <summary>What the search of that order found, or null.</summary>
    public SeatFind? Find { get; init; }

    /// <summary>What the seat wrote down for itself, or null.</summary>
    public string? Notes { get; init; }

    /// <summary>The cast that the newest order started, or null.</summary>
    public SeatCastMark? Cast { get; init; }

    /// <summary>
    /// The ids of the own units when the seat agreed that somebody joins it, or nothing before that. A unit of the seat
    /// that is not in it joined with the newest order.
    /// </summary>
    public IReadOnlyList<int> UnitsBeforeJoin { get; init; } = [];

    /// <summary>What the windows of talks said on this day when it was not what a view said.</summary>
    public IReadOnlyList<SeatAsking> Askings { get; init; } = [];

    /// <summary>The offers between the seat and the other players in the last days, the oldest first. The event lists of the game forget them earlier.</summary>
    public IReadOnlyList<SeatProposal> Proposals { get; init; } = [];

    /// <summary>The sites in the order of their numbers.</summary>
    public required IReadOnlyList<SeatSite> Sites { get; init; }

    /// <summary>The armies of the others in the order of their numbers.</summary>
    public required IReadOnlyList<SeatContact> Contacts { get; init; }

    public required IReadOnlyList<SeatJourney> Journeys { get; init; }

    /// <summary>The goals that ended and that no answered view told yet, the oldest first.</summary>
    public IReadOnlyList<SeatEndedGoal> EndedGoals { get; init; } = [];

    /// <summary>The goals that the seat cannot give again on this day.</summary>
    public IReadOnlyList<SeatClosedGoal> ClosedGoals { get; init; } = [];

    /// <summary>The item bags on the ground in the order of their numbers.</summary>
    public IReadOnlyList<SeatBag> Bags { get; init; } = [];

    public int NextBagNumber { get; init; } = 1;

    /// <summary>The magic ice that the seat made.</summary>
    public IReadOnlyList<SeatIce> Ice { get; init; } = [];

    /// <summary>The own turn of the newest observation, or null in the record of an older build.</summary>
    public int? Turn { get; init; }

    /// <summary>The bridges that a ship can go under.</summary>
    public required IReadOnlyList<SeatBridge> Bridges { get; init; }

    /// <summary>For each level the ground of its fields, row by row, as base64 of the values of <see cref="SeatGround"/>.</summary>
    public required IReadOnlyList<string> Ground { get; init; }

    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatSightings does not support identity hashing on the game thread (issue 417).");
}

/// <summary>The hit points of an own unit.</summary>
public readonly record struct SeatHealth(int Unit, int HitPoints);

public sealed record SeatBridge(MapCoordinate Place, IReadOnlyList<FieldLink> Links)
{
    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatBridge does not support identity hashing on the game thread (issue 417).");
}

public enum SeatSiteKind
{
    /// <summary>A passage or a sign. Routes use it, and it is no place to go to.</summary>
    Other,
    Town,

    /// <summary>A mine, a farm or another site that a player can own.</summary>
    Holding,

    /// <summary>A site with guards and treasure inside. A way ends on it, and a search is an order of its own.</summary>
    Ruin,
}

/// <summary>What a place pays the seat each day once it is its own and has no work, and what a rebuild costs, as the seat saw it at its last look.</summary>
/// <param name="Gold">The gold, with the crop fields that the seat saw.</param>
/// <param name="Power">The power for the spheres of the leader of the seat.</param>
/// <param name="CanChange">Whether the number can change while nobody of the seat looks: crop fields come and burn.</param>
public readonly record struct SeatYield(int Gold, int Power, bool CanChange, int RebuildGold, int RebuildDays);

/// <summary>A site that the seat saw, as it was on the day of the sighting.</summary>
public sealed record SeatSite
{
    public required int Number { get; init; }

    public required SeatSiteKind Kind { get; init; }

    public required string Name { get; init; }

    public required MapCoordinate Place { get; init; }

    /// <summary>Every field that the site covers.</summary>
    public required IReadOnlyList<MapCoordinate> Fields { get; init; }

    /// <summary>The last day on which the seat saw the site, or null for one that only the explored map shows.</summary>
    public int? SeenDay { get; init; }

    /// <summary>Whether the seat sees it at the moment of this record.</summary>
    public bool IsSeen { get; init; }

    /// <summary>The number of the owner, 0 for the independents, or null for nobody. It has a meaning only with a <see cref="SeenDay"/>.</summary>
    public int? Owner { get; init; }

    /// <summary>The day on which the seat lost the site without a look at the new owner, or null. The next look ends that.</summary>
    public int? LostDay { get; init; }

    /// <summary>Whether the seat knows who owns the site. A look at the new owner of a lost site tells something new, and it is no change of the owner.</summary>
    [JsonIgnore]
    public bool IsOwnerKnown => SeenDay is not null && LostDay is null;

    /// <summary>Whether the cursor of the player shows a talk over this town of the independents and not an attack.</summary>
    public bool WouldTalk { get; init; }

    /// <summary>Whether nobody enters it without a fight or a talk while it has another owner.</summary>
    public bool IsGuarded { get; init; }

    public bool IsRazed { get; init; }

    /// <summary>Whether walls stand around it. What units can do there is the answer of <see cref="SeatScout.FindWallOutlook"/>.</summary>
    public bool HasWalls { get; init; }

    /// <summary>Whether somebody already took what is inside.</summary>
    public bool IsSearched { get; init; }

    /// <summary>Whether the seat has to hold it to win.</summary>
    public bool IsVictorySite { get; init; }

    /// <summary>How many crop fields of a town or a farm the seat saw at its last look.</summary>
    public int CropCount { get; init; }

    /// <summary>
    /// What the site pays and what a rebuild costs, or null when the seat does not know it: nobody looked at the town or
    /// the farm yet, or the record is from an older build.
    /// </summary>
    public SeatYield? Yield { get; init; }

    /// <summary>Where the site leads to. The seat uses a link when it knows the ground at both ends.</summary>
    public IReadOnlyList<FieldLink> Links { get; init; } = [];

    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatSite does not support identity hashing on the game thread (issue 417).");
}

/// <summary>An army of another player that the seat saw, as it was on the day of the sighting.</summary>
public sealed record SeatContact
{
    public required int Number { get; init; }

    /// <summary>The number of its player, 0 for the independents.</summary>
    public required int Player { get; init; }

    public required MapCoordinate Place { get; init; }

    public required int SeenDay { get; init; }

    /// <summary>The first day on which the seat saw it, or null in the record of an older build.</summary>
    public int? FirstDay { get; init; }

    /// <summary>Whether the seat ever saw it on another field than before.</summary>
    public bool HasMoved { get; init; }

    /// <summary>Whether it stood still since an earlier day, as far as the seat saw.</summary>
    [JsonIgnore]
    public bool StandsStill => !HasMoved && SeenDay > FirstDay;

    /// <summary>Whether the seat sees it at the moment of this record.</summary>
    public bool IsSeen { get; init; }

    /// <summary>Whether the seat saw the field without this army later. Nobody knows where it went.</summary>
    public bool HasLeft { get; init; }

    /// <summary>Whether the cursor of the player shows a talk over this army of the independents and not an attack.</summary>
    public bool WouldTalk { get; init; }

    /// <summary>The units that the seat detected.</summary>
    public required IReadOnlyList<SeatContactUnit> Units { get; init; }

    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatContact does not support identity hashing on the game thread (issue 417).");
}

/// <summary>A unit with the values that its window shows.</summary>
/// <param name="Id">The number of the unit in the game, which finds it in a battle. No text shows it. The record of an older build has none.</param>
public sealed record SeatContactUnit(string Name, bool IsHero, int HitPoints, int Attack, int Defense, int Moves, MoveTypes MoveTypes, int? Id = null)
{
    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatContactUnit does not support identity hashing on the game thread (issue 417).");
}

/// <summary>An order to go to a place that lasts for several days.</summary>
public sealed record SeatJourney
{
    public required SeatGroup Group { get; init; }

    public required SeatTarget Target { get; init; }

    /// <summary>What the units do after the arrival and after a loss, or null for an order to go that ends there.</summary>
    public SeatGoal? Goal { get; init; }

    /// <summary>The field where the units stand, whoever moved them. Units that are not in one army anymore stop the journey, and it keeps their last field. A goal goes on with the largest part of them.</summary>
    public required MapCoordinate Place { get; init; }

    /// <summary>Whether the seat said that the units end a day on magic ice that can melt under them.</summary>
    public bool TakesIceRisk { get; init; }

    /// <summary>Whether the units walk at this moment. The order that moves them looks out for enemies itself, and it goes on after a load.</summary>
    public bool IsUnderWay { get; init; }

    /// <summary>The day of the arrival in the plan of the first day, or null before that plan.</summary>
    public int? ArrivalDay { get; init; }

    /// <summary>The last day on which the units walked, or null before the first step.</summary>
    public int? WalkedDay { get; init; }

    /// <summary>The foreign armies that the seat knew when it gave the order or last ended a turn with it, and their fields.</summary>
    public required IReadOnlyList<SeatKnownArmy> KnownArmies { get; init; }

    /// <summary>Why the journey does not go on, or null. It stays in the record until the seat answered a view that says it.</summary>
    public string? StopReason { get; init; }

    /// <summary>The number of the army that the reason is about, or null. When its units joined another army it is that one.</summary>
    public int? StopContact { get; init; }

    /// <summary>What became of that army when the view has no line for it anymore, or an empty text.</summary>
    public string StopEnd { get; init; } = "";

    /// <summary>The reason as the seat reads it, or null.</summary>
    [JsonIgnore]
    public string? StopText => StopReason is null ? null : $"{StopReason}{StopEnd}";

    /// <summary>Whether the seat answered a view that told about the stop.</summary>
    public bool IsStopShown { get; init; }

    /// <summary>Whether the end of a turn already waited because of the stop. It waits once, also for a program that does not answer.</summary>
    public bool IsStopReported { get; init; }

    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatJourney does not support identity hashing on the game thread (issue 417).");
}

public readonly record struct SeatKnownArmy(int Number, MapCoordinate Place);

/// <summary>The target of an order to go: a site, an item bag, or the edge of the unknown land without both.</summary>
/// <param name="Name">The handle and the name that the view shows.</param>
/// <param name="IsOwnerKnown">Whether the seat knew who owns the site at the time of the order.</param>
/// <param name="Owner">That owner.</param>
/// <param name="Bag">The number of the item bag that the units go to, or null for another target.</param>
public sealed record SeatTarget(string Name, MapCoordinate Place, int? Site = null, bool IsOwnerKnown = false, int? Owner = null, int? Bag = null)
{
    /// <summary>Whether the way of these units ends on the field.</summary>
    internal bool IsReached(SeatScout scout, SeatLand land, MapCoordinate field, IReadOnlyList<SeatUnit> units)
        => Site is { } number
            ? scout.FindSite(number) is { } site && SeatUnits.IsArrival(scout, land: land, site: site, field: field, units: units)
            : field == Place;

    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatTarget does not support identity hashing on the game thread (issue 417).");
}
