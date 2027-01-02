using System.Globalization;
using System.Text.Json.Serialization;
using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;

namespace Aow.Game.Seats;

/// <summary>
/// One order that a view offers to its seat. It holds ids and places and no game object, so a reply that arrives
/// late finds the game as it is then. <see cref="Refusal"/> asks the rules again when the order runs. The journal
/// stores the offer, so each constructor parameter has a public property.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(SeatBuildOffer), typeDiscriminator: "build")]
[JsonDerivedType(typeof(SeatInstallOffer), typeDiscriminator: "install")]
[JsonDerivedType(typeof(SeatWallOffer), typeDiscriminator: "wall")]
[JsonDerivedType(typeof(SeatUpgradeOffer), typeDiscriminator: "upgrade")]
[JsonDerivedType(typeof(SeatMigrateOffer), typeDiscriminator: "migrate")]
[JsonDerivedType(typeof(SeatLootOffer), typeDiscriminator: "loot")]
[JsonDerivedType(typeof(SeatRazeOffer), typeDiscriminator: "raze")]
[JsonDerivedType(typeof(SeatRebuildOffer), typeDiscriminator: "rebuild")]
[JsonDerivedType(typeof(SeatStopWorkOffer), typeDiscriminator: "stopWork")]
[JsonDerivedType(typeof(SeatStepOffer), typeDiscriminator: "step")]
[JsonDerivedType(typeof(SeatGoOffer), typeDiscriminator: "go")]
[JsonDerivedType(typeof(SeatAttackOffer), typeDiscriminator: "attack")]
[JsonDerivedType(typeof(SeatTalkOffer), typeDiscriminator: "talk")]
[JsonDerivedType(typeof(SeatSearchOffer), typeDiscriminator: "search")]
[JsonDerivedType(typeof(SeatPickOffer), typeDiscriminator: "pick")]
[JsonDerivedType(typeof(SeatHireOffer), typeDiscriminator: "hire")]
[JsonDerivedType(typeof(SeatLevelOffer), typeDiscriminator: "level")]
[JsonDerivedType(typeof(SeatStudyOffer), typeDiscriminator: "study")]
[JsonDerivedType(typeof(SeatCastOffer), typeDiscriminator: "cast")]
[JsonDerivedType(typeof(SeatPrepareOffer), typeDiscriminator: "prepare")]
[JsonDerivedType(typeof(SeatStopCastOffer), typeDiscriminator: "stopCast")]
[JsonDerivedType(typeof(SeatPowerOffer), typeDiscriminator: "power")]
[JsonDerivedType(typeof(SeatDismissOffer), typeDiscriminator: "dismiss")]
[JsonDerivedType(typeof(SeatGoalOffer), typeDiscriminator: "goal")]
[JsonDerivedType(typeof(SeatAnswerOffer), typeDiscriminator: "answer")]
[JsonDerivedType(typeof(SeatOvertureOffer), typeDiscriminator: "overture")]
[JsonDerivedType(typeof(SeatHaltOffer), typeDiscriminator: "halt")]
[JsonDerivedType(typeof(SeatSurrenderOffer), typeDiscriminator: "surrender")]
[JsonDerivedType(typeof(SeatEndOffer), typeDiscriminator: "end")]
[JsonDerivedType(typeof(SeatUnknownOffer), typeDiscriminator: "unknown")]
public abstract class SeatOffer(string handle)
{
    public string Handle => handle;

    /// <summary>The units that an order on this offer chooses from, in the order of the view.</summary>
    public virtual IReadOnlyList<SeatUnit> Units => [];

    /// <summary>How many choices an order on this offer picks from by their numbers, 0 for an offer without choices.</summary>
    [JsonIgnore]
    public virtual int ChoiceCount => 0;

    [JsonIgnore]
    public virtual bool EndsTurn => false;

    /// <summary>The id of a unit that leaves the seat with this order, or null. No later order of the reply has this unit.</summary>
    public virtual int? LeavingUnit => null;

    /// <summary>Whether a reply with this order holds no other one.</summary>
    [JsonIgnore]
    public virtual bool IsAlone => false;

    /// <summary>The city or the army that the order is about.</summary>
    public abstract string Subject { get; }

    /// <summary>Whether this order makes no sense after <paramref name="earlier"/> failed.</summary>
    public virtual bool DependsOn(SeatOffer earlier) => earlier.Subject == Subject;

    /// <summary>Whether the end of the turn waits for the seat after this order failed.</summary>
    internal virtual bool HoldsTurn(SeatScout scout, IReadOnlyList<SeatUnit> units) => true;

    public abstract string Describe(IReadOnlyList<SeatUnit> units);

    /// <summary>The same offer with the choices of a reply.</summary>
    public virtual SeatOffer Choose(IReadOnlyList<int> numbers) => throw new NotSupportedException($"{Handle} has no choices.");

    /// <summary>Why the order is not legal now, or null when it is.</summary>
    internal abstract string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units);

    /// <summary>Gives the order to the game. Only after <see cref="Refusal"/> returned null.</summary>
    internal abstract SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units);

    /// <summary>Goes on with an order that a save interrupted, when the loaded map does not show its end.</summary>
    internal virtual SeatProgress Resume(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => Refusal(scout, units: units) is { } refusal ? SeatProgress.Refused(refusal) : Start(scout, units: units);

    /// <summary>Where the running order is. Asked when the game is idle again.</summary>
    /// <param name="isWanted">Whether the reply with the order still holds. The player can drop it.</param>
    internal virtual SeatProgress Continue(SeatScout scout, IReadOnlyList<SeatUnit> units, bool isWanted)
        => FindEffect(scout, units: units) ?? SeatProgress.Refused(SeatText.OrderHadNoEffect);

    /// <summary>How the order ended, as the game and the record show it at this moment, or null when they show no end.</summary>
    internal abstract SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units);

    /// <summary>Whether the order can take more than one command of the game.</summary>
    internal virtual bool IsErrand => false;

    /// <summary>Whether the order itself answers this question of the game, so that no window opens while it runs.</summary>
    internal virtual bool Answers(EventLog log) => false;

    private protected static SeatProgress? Ended(bool hasTakenEffect) => hasTakenEffect ? SeatProgress.Done() : null;

    private protected static SeatProgress Started(bool isAccepted) => isAccepted ? SeatProgress.Running() : SeatProgress.Refused(SeatText.OrderHadNoEffect);

    private protected static string Format(string text, params object[] arguments) => string.Format(CultureInfo.InvariantCulture, format: text, args: arguments);
}

/// <summary>Moves chosen units of one army to a neighbor field.</summary>
internal sealed class SeatStepOffer(string handle, string subject, MapCoordinate source, MapCoordinate target, IReadOnlyList<SeatUnit> units) : SeatOffer(handle)
{
    // A path holds the field where it starts and each field that it enters.
    private const int DirectPathCount = 2;

    public override IReadOnlyList<SeatUnit> Units => units;

    public override string Subject => subject;

    public MapCoordinate Source => source;

    public MapCoordinate Target => target;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.StepDescription, string.Join(", ", values: units.Select(static unit => unit.Name)), target.X, target.Y);

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units)
    {
        StrategicMap map = scout.Map;
        PlayerId seat = scout.Seat;
        if (SeatUnits.Find(map, seat: seat, units: units) is not (var sprite, var selection))
        {
            return SeatText.UnitsAreGone;
        }

        if (map.FoggedForPlayer(target.X, target.Y, mapLevel: target.MapLevel, player: seat))
        {
            return SeatText.TargetIsHidden;
        }

        MapField field = map.MapContainer.GetField(target.X, target.Y, target.MapLevel);
        MoveAction action = field.GetMoveAction(seat);
        if (action is MoveAction.Attack or MoveAction.Negotiate)
        {
            return SeatText.TargetIsTaken;
        }

        SeatGround ground = scout.GroundAt(target);
        if (SeatUnits.CarrierProblem(sprite.Army, units: selection, hasWay: walker => walker.CostOf(ground) != MovePoints.Impassable) is { } problem)
        {
            return problem;
        }

        if (action == MoveAction.Combine && field.FindArmyHexSprite() is { Army: var joined } && !joined.CanCombine(sprite.Army, units: selection))
        {
            return SeatText.TargetIsFull;
        }

        using MoveControlSettings path = ArmyHexSprite.FindPath(sprite, units: selection, target.X, target.Y, mapLevel: target.MapLevel);
        return path.Path.Count != DirectPathCount
            ? SeatText.NoDirectStep
            : path.Path.MovePointsToPosition(sprite.Army.MovePoints(selection)) != 0 ? SeatText.NotEnoughMovement : null;
    }

    internal override SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units)
    {
        (ArmyHexSprite sprite, TroopSelection selection) = SeatUnits.Find(scout.Map, seat: scout.Seat, units: units)!.Value;
        scout.TakeUnits(units);
        return Started(ArmyHexSprite.MoveArmyMapCoordinate(sprite, units: selection, target.X, target.Y, mapLevel: target.MapLevel, force: false));
    }

    internal override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units) => Ended(scout.FindUnits(units) == target);
}

/// <summary>An order that takes several commands of the game, which a <see cref="SeatErrand"/> gives one after the other.</summary>
internal abstract class SeatErrandOffer(string handle) : SeatOffer(handle)
{
    internal override bool IsErrand => true;

    /// <param name="isResumed">Whether a save interrupted the order. Its journey is in the record then.</param>
    private protected abstract SeatErrand CreateErrand(SeatScout scout, IReadOnlyList<SeatUnit> units, bool isResumed);

    internal override SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units)
    {
        scout.Errand = CreateErrand(scout, units: units, isResumed: false);
        SeatProgress progress = scout.Errand.Next();
        return progress.State == SeatOrderState.Stopped && !EndsTurn ? SeatProgress.Refused(progress.Reason!) : progress;
    }

    internal override SeatProgress Resume(SeatScout scout, IReadOnlyList<SeatUnit> units)
    {
        scout.Errand = CreateErrand(scout, units: units, isResumed: true);
        return scout.Errand.Next();
    }

    internal override SeatProgress Continue(SeatScout scout, IReadOnlyList<SeatUnit> units, bool isWanted)
    {
        SeatErrand errand = scout.Errand!;
        if (isWanted || !errand.CanBreakOff)
        {
            return errand.Next();
        }

        errand.BreakOff();
        return new SeatProgress(SeatOrderState.Cancelled, Reason: SeatText.CancelledOnTheWay);
    }
}

/// <summary>Sends chosen units of one army to a place. What does not fit into this day goes on when the seat ends its turns.</summary>
/// <param name="takesIceRisk">Whether a day of the way can end on magic ice that melts under the units.</param>
internal sealed class SeatGoOffer(string handle, string subject, SeatTarget target, IReadOnlyList<SeatUnit> units, bool takesIceRisk = false) : SeatErrandOffer(handle)
{
    public override IReadOnlyList<SeatUnit> Units => units;

    public override string Subject => subject;

    public SeatTarget Target => target;

    public bool TakesIceRisk => takesIceRisk;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.GoDescription, string.Join(", ", values: units.Select(static unit => unit.Name)), target.Name);

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units)
    {
        if (SeatUnits.Find(scout.Map, seat: scout.Seat, units: units) is not { Sprite.Army: var army, Units: var selection })
        {
            return SeatText.UnitsAreGone;
        }

        SeatLand land = new(scout);
        return SeatUnits.CarrierProblem(army, units: selection, hasWay: walker => land.HasRoute(army.Location, walker: walker, isGoal: field => target.IsReached(scout, land: land, field: field, units: units)))
            ?? (takesIceRisk ? null : SeatIceRules.ProblemOf(scout, army: army, group: selection, units: units, target: target, entersTarget: false));
    }

    internal override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => scout.FindUnits(units) is not { } place || scout.FindJourney(units) is not { } journey
            ? null
            : scout.FindAlarm(journey with { Place = place }) is { } contact
            ? SeatProgress.Stopped(SeatScout.AlarmText(contact))
            : target.IsReached(scout, land: new SeatLand(scout), field: place, units: units) ? SeatProgress.Done(SeatTravel.ArrivalText(place)) : null;

    private protected override SeatErrand CreateErrand(SeatScout scout, IReadOnlyList<SeatUnit> units, bool isResumed)
        => new SeatTravel(scout, journey: SeatMarch.TakeJourney(scout, units: units, target: target, isResumed: isResumed, takesIceRisk: takesIceRisk));
}

/// <summary>Attacks a target that the seat sees, with a fast battle.</summary>
/// <param name="takesIceRisk">Whether the units can end the day on magic ice that melts under them.</param>
internal sealed class SeatAttackOffer(string handle, string subject, SeatPrey prey, IReadOnlyList<SeatUnit> units, bool takesIceRisk = false) : SeatErrandOffer(handle)
{
    public override IReadOnlyList<SeatUnit> Units => units;

    public override string Subject => subject;

    public SeatPrey Prey => prey;

    public bool TakesIceRisk => takesIceRisk;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.AttackDescription, prey.Name, string.Join(", ", values: units.Select(static unit => unit.Name)));

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units)
        => SeatUnits.Find(scout.Map, seat: scout.Seat, units: units) is not { Sprite.Army: var army, Units: var selection }
            ? SeatText.UnitsAreGone
            : prey.FindChange(scout)?.Text ?? SeatUnits.ApproachProblem(scout, army: army, units: selection, target: prey.Place)
                ?? (takesIceRisk ? null : SeatIceRules.ApproachProblem(scout, army: army, group: selection, target: prey.Place));

    internal override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units) => prey.FindOutcome(scout, units: units);

    private protected override SeatErrand CreateErrand(SeatScout scout, IReadOnlyList<SeatUnit> units, bool isResumed)
        => new SeatAssault(scout, prey: prey, journey: SeatMarch.TakeJourney(scout, units: units, target: new SeatTarget(prey.Name, Place: prey.Place), isResumed: isResumed, takesIceRisk: takesIceRisk));
}

/// <summary>Ends a journey. The units stay where they are.</summary>
internal sealed class SeatHaltOffer(string handle, string subject, string target, IReadOnlyList<SeatUnit> travelers) : SeatOffer(handle)
{
    public override string Subject => subject;

    public string Target => target;

    public IReadOnlyList<SeatUnit> Travelers => travelers;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.HaltDescription, target);

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units) => null;

    internal override SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units)
    {
        scout.TakeUnits(travelers, reason: SeatText.GoalWasHalted);
        return SeatProgress.Done();
    }

    internal override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units) => Ended(!scout.Journeys.Any(journey => travelers.Any(journey.Group.Includes)));
}

/// <summary>Gives the game up, as the button of the game menu does. The seat has lost then.</summary>
internal sealed class SeatSurrenderOffer() : SeatOffer(SurrenderHandle)
{
    public const string SurrenderHandle = "SURRENDER";

    [JsonIgnore]
    public override bool EndsTurn => true;

    [JsonIgnore]
    public override bool IsAlone => true;

    public override string Subject => SurrenderHandle;

    public override string Describe(IReadOnlyList<SeatUnit> units) => SeatText.SurrenderDescription;

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units) => null;

    internal override SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units) => Started(scout.Player.Surrender());

    internal override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units) => Ended(scout.Player.GameOverStatus == GameOverStatus.Lost);
}

/// <summary>
/// An order of a reply with a name that the view did not have. It is refused when its place in the reply comes, and the
/// other orders run without it. Only the end of the turn waits, so the seat reads about it on the same day.
/// </summary>
internal sealed class SeatUnknownOffer(string handle) : SeatOffer(handle)
{
    /// <summary>The longest part of the name that the receipt repeats.</summary>
    private const int LongestName = 40;

    // The name alone can be the one of a city or an army, and its other orders do not wait for this one.
    public override string Subject => $"?{Handle}";

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.UnknownDescription, Handle.Length <= LongestName ? Handle : $"{Handle[..LongestName]}...");

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units) => SeatText.NoSuchOffer;

    internal override SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units) => throw new InvalidOperationException($"{Handle} is no offer.");

    internal override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units) => null;
}

/// <summary>Walks the journeys and ends the turn of the seat. It waits for every order before it.</summary>
internal sealed class SeatEndOffer(int day) : SeatErrandOffer(EndHandle)
{
    public const string EndHandle = "END";

    [JsonIgnore]
    public override bool EndsTurn => true;

    public int Day => day;

    public override string Subject => EndHandle;

    public override bool DependsOn(SeatOffer earlier) => true;

    public override string Describe(IReadOnlyList<SeatUnit> units) => SeatText.EndDescription;

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units) => null;

    internal override SeatProgress? FindEffect(SeatScout scout, IReadOnlyList<SeatUnit> units) => Ended(scout.Map.CurrentPlayer != scout.Seat || scout.Map.Day != day);

    private protected override SeatErrand CreateErrand(SeatScout scout, IReadOnlyList<SeatUnit> units, bool isResumed) => new SeatTurnEnd(scout, isResumed: isResumed);
}
