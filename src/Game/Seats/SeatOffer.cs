using System.Globalization;
using Aow.Game.Draw;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;

namespace Aow.Game.Seats;

/// <summary>
/// One order that a view offers to its seat. It holds ids and places and no game object, so a reply that arrives
/// late finds the game as it is then. <see cref="Refusal"/> asks the rules again when the order runs.
/// </summary>
public abstract class SeatOffer(string handle)
{
    public string Handle => handle;

    /// <summary>The units that an order on this offer chooses from, in the order of the view.</summary>
    public virtual IReadOnlyList<SeatUnit> Units => [];

    public virtual bool EndsTurn => false;

    /// <summary>The city or the army that the order is about.</summary>
    protected abstract string Subject { get; }

    /// <summary>Whether this order makes no sense after <paramref name="earlier"/> failed.</summary>
    public virtual bool DependsOn(SeatOffer earlier) => earlier.Subject == Subject;

    public abstract string Describe(IReadOnlyList<SeatUnit> units);

    /// <summary>Why the order is not legal now, or null when it is.</summary>
    internal abstract string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units);

    /// <summary>Gives the order to the game. Only after <see cref="Refusal"/> returned null.</summary>
    internal abstract SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units);

    /// <summary>Where the running order is. Asked when the game is idle again.</summary>
    /// <param name="isWanted">Whether the reply with the order still holds. The player can drop it.</param>
    internal abstract SeatProgress Continue(SeatScout scout, IReadOnlyList<SeatUnit> units, bool isWanted);

    private protected static SeatProgress Ended(bool hasTakenEffect) => hasTakenEffect ? SeatProgress.Done() : SeatProgress.Refused(SeatText.OrderHadNoEffect);

    private protected static SeatProgress Started(bool isAccepted) => isAccepted ? SeatProgress.Running() : SeatProgress.Refused(SeatText.OrderHadNoEffect);

    private protected static string Format(string text, params object[] arguments) => string.Format(CultureInfo.InvariantCulture, format: text, args: arguments);
}

/// <summary>A unit of a view: its id in the game and the name that the view shows.</summary>
public readonly record struct SeatUnit(int Id, string Name);

/// <summary>Starts to build one unit in an idle city.</summary>
internal sealed class SeatBuildOffer(string handle, string subject, MapCoordinate city, string cityName, int slot, int unitIndex, string unitName) : SeatOffer(handle)
{
    protected override string Subject => subject;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.BuildDescription, unitName, cityName);

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units)
    {
        if (FindCity(scout.Map) is not { } target || target.Player != scout.Seat)
        {
            return SeatText.CityIsGone;
        }

        ProductionControl production = target.Production;
        return production.Queue.Count != 0
            ? SeatText.CityIsBusy
            : slot >= production.UnitProductions.Count || production.UnitProductions[slot].UnitIndex != unitIndex
            ? SeatText.UnitIsNotOffered
            : CanBuild(target, slot: slot) is { IsAllowed: false } verdict ? verdict.Text ?? SeatText.CityRefuses : null;
    }

    internal override SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units) => Started(FindCity(scout.Map)!.Produce(slot, queue: false));

    internal override SeatProgress Continue(SeatScout scout, IReadOnlyList<SeatUnit> units, bool isWanted)
        => Ended(FindCity(scout.Map) is { Production: { Queue.Count: not 0, Status: ProductionControlStatus.Producing } } target && target.Player == scout.Seat);

    /// <summary>Whether the city starts this unit now. The city itself also queues a unit that the player cannot pay, and it waits there.</summary>
    internal static Verdict CanBuild(City city, int slot) => city.CanProduce(slot, queue: false) is { IsAllowed: false } refusal ? refusal : new ProduceUnit(slot, GroupId: 0).CanExecute(city.Production);

    private City? FindCity(StrategicMap map) => map.MapContainer.GetField(city.X, city.Y, city.MapLevel).FindNoneTransparentHexSprite<City>();
}

/// <summary>Moves chosen units of one army to a neighbor field.</summary>
internal sealed class SeatStepOffer(string handle, string subject, MapCoordinate source, MapCoordinate target, IReadOnlyList<SeatUnit> units) : SeatOffer(handle)
{
    // A path holds the field where it starts and each field that it enters.
    private const int DirectPathCount = 2;

    public override IReadOnlyList<SeatUnit> Units => units;

    protected override string Subject => subject;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.StepDescription, string.Join(", ", values: units.Select(static unit => unit.Name)), target.X, target.Y);

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units)
    {
        StrategicMap map = scout.Map;
        PlayerId seat = scout.Seat;
        if (SeatUnits.Find(map, seat: seat, location: source, units: units) is not { Sprite: var sprite, Units: var selection })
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

        if (action == MoveAction.Combine && !field.FindArmyHexSprite()!.Army.CanCombine(sprite.Army, units: selection))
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
        (ArmyHexSprite sprite, TroopSelection selection) = SeatUnits.Find(scout.Map, seat: scout.Seat, location: source, units: units)!.Value;
        scout.Drop(units);
        return Started(ArmyHexSprite.MoveArmyMapCoordinate(sprite, units: selection, target.X, target.Y, mapLevel: target.MapLevel, force: false));
    }

    internal override SeatProgress Continue(SeatScout scout, IReadOnlyList<SeatUnit> units, bool isWanted)
        => Ended(SeatUnits.Find(scout.Map, seat: scout.Seat, location: target, units: units) is not null);
}

/// <summary>An order that takes several commands of the game, which a <see cref="SeatErrand"/> gives one after the other.</summary>
internal abstract class SeatErrandOffer(string handle) : SeatOffer(handle)
{
    private protected abstract SeatErrand CreateErrand(SeatScout scout, IReadOnlyList<SeatUnit> units);

    internal override SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units)
    {
        scout.Errand = CreateErrand(scout, units: units);
        SeatProgress progress = scout.Errand.Next();
        return progress.State == SeatOrderState.Stopped && !EndsTurn ? SeatProgress.Refused(progress.Reason!) : progress;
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
internal sealed class SeatGoOffer(string handle, string subject, MapCoordinate source, SeatTarget target, IReadOnlyList<SeatUnit> units) : SeatErrandOffer(handle)
{
    public override IReadOnlyList<SeatUnit> Units => units;

    protected override string Subject => subject;

    public MapCoordinate Source => source;

    public SeatTarget Target => target;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.GoDescription, string.Join(", ", values: units.Select(static unit => unit.Name)), target.Name);

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units)
    {
        if (SeatUnits.Find(scout.Map, seat: scout.Seat, location: source, units: units) is not { Sprite.Army: var army, Units: var selection })
        {
            return SeatText.UnitsAreGone;
        }

        SeatLand land = new(scout);
        return SeatUnits.CarrierProblem(army, units: selection, hasWay: walker => land.FindRoute(source, walker: walker, isGoal: IsGoal) is not null);

        bool IsGoal(MapCoordinate field)
            => target.Site is { } number
                ? scout.FindSite(number) is { } site && SeatUnits.IsArrival(scout, land: land, site: site, field: field, units: units)
                : field == target.Place;
    }

    private protected override SeatErrand CreateErrand(SeatScout scout, IReadOnlyList<SeatUnit> units)
    {
        scout.Drop(units);
        return new SeatTravel(scout, journey: new SeatJourney { Units = units, Target = target, Place = source, KnownArmies = scout.KnownArmies() });
    }
}

/// <summary>Attacks a target that the seat sees, with a fast battle.</summary>
internal sealed class SeatAttackOffer(string handle, string subject, MapCoordinate source, SeatPrey prey, IReadOnlyList<SeatUnit> units) : SeatErrandOffer(handle)
{
    public override IReadOnlyList<SeatUnit> Units => units;

    protected override string Subject => subject;

    public MapCoordinate Source => source;

    public SeatPrey Prey => prey;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.AttackDescription, prey.Name, string.Join(", ", values: units.Select(static unit => unit.Name)));

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units)
    {
        if (SeatUnits.Find(scout.Map, seat: scout.Seat, location: source, units: units) is not { Sprite.Army: var army, Units: var selection })
        {
            return SeatText.UnitsAreGone;
        }

        SeatLand land = new(scout);
        return prey.FindChange(scout) ?? SeatUnits.CarrierProblem(army, units: selection, hasWay: walker => land.EntryCost(walker, field: prey.Place) != MovePoints.Impassable
            && land.FindRoute(source, walker: walker, isGoal: field => SeatScout.Distance(field, second: prey.Place) == 1 && (field == source || land.IsFree(field))) is not null);
    }

    private protected override SeatErrand CreateErrand(SeatScout scout, IReadOnlyList<SeatUnit> units)
    {
        scout.Drop(units);
        return new SeatAssault(scout, prey: prey, units: units, source: source);
    }
}

/// <summary>Ends a journey. The units stay where they are.</summary>
internal sealed class SeatHaltOffer(string handle, string subject, string target, IReadOnlyList<SeatUnit> travelers) : SeatOffer(handle)
{
    protected override string Subject => subject;

    public string Target => target;

    public IReadOnlyList<SeatUnit> Travelers => travelers;

    public override string Describe(IReadOnlyList<SeatUnit> units) => Format(SeatText.HaltDescription, target);

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units) => null;

    internal override SeatProgress Start(SeatScout scout, IReadOnlyList<SeatUnit> units)
    {
        scout.Drop(travelers);
        return SeatProgress.Done();
    }

    internal override SeatProgress Continue(SeatScout scout, IReadOnlyList<SeatUnit> units, bool isWanted) => SeatProgress.Done();
}

/// <summary>Walks the journeys and ends the turn of the seat. It waits for every order before it.</summary>
internal sealed class SeatEndOffer(int day) : SeatErrandOffer(EndHandle)
{
    public const string EndHandle = "END";

    public override bool EndsTurn => true;

    public int Day => day;

    protected override string Subject => EndHandle;

    public override bool DependsOn(SeatOffer earlier) => true;

    public override string Describe(IReadOnlyList<SeatUnit> units) => SeatText.EndDescription;

    internal override string? Refusal(SeatScout scout, IReadOnlyList<SeatUnit> units) => null;

    private protected override SeatErrand CreateErrand(SeatScout scout, IReadOnlyList<SeatUnit> units) => new SeatTurnEnd(scout);
}
