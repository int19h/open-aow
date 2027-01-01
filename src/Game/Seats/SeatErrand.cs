using System.Globalization;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;

namespace Aow.Game.Seats;

/// <summary>Where an order is: <see cref="SeatOrderState.Running"/> while the game needs frames for it, or how it ended.</summary>
/// <param name="Reason">What the seat reads about the end, or null.</param>
internal readonly record struct SeatProgress(SeatOrderState State, string? Reason = null)
{
    public static SeatProgress Running() => new(SeatOrderState.Running);

    public static SeatProgress Done(string? news = null) => new(SeatOrderState.Done, Reason: news);

    public static SeatProgress Stopped(string reason) => new(SeatOrderState.Stopped, Reason: reason);

    public static SeatProgress Refused(string reason) => new(SeatOrderState.Refused, Reason: reason);
}

/// <summary>
/// An order that takes more than one command of the game. Each command is one that a player gives with a click, and
/// before each one the errand looks again at what the seat knows.
/// </summary>
internal abstract class SeatErrand(SeatScout scout)
{
    protected SeatScout Scout => scout;

    /// <summary>Whether the order can end between two commands of the game when the player drops it.</summary>
    public abstract bool CanBreakOff { get; }

    /// <summary>Goes on when the game is idle.</summary>
    public abstract SeatProgress Next();

    /// <summary>Forgets what is left of the order.</summary>
    public virtual void BreakOff()
    {
    }

    private protected static string Text(string format, params object[] arguments) => string.Format(CultureInfo.InvariantCulture, format, args: arguments);
}

/// <summary>Brings units to a field step by step. Neither a fight nor a talk starts here.</summary>
internal abstract class SeatMarch(SeatScout scout) : SeatErrand(scout)
{
    /// <summary>The units stop when the plan grows by more days than this. An army on the way costs a detour.</summary>
    private const int SpareDayCount = 2;

    private MapCoordinate? _stepSource;

    private protected abstract SeatJourney Journey { get; set; }

    /// <summary>Why the units do not go on, or null. Asked before each step.</summary>
    private protected abstract string? FindStop(SeatLand land);

    private protected abstract bool IsGoal(SeatLand land, MapCoordinate field);

    private protected abstract SeatProgress Arrive();

    private protected abstract SeatProgress EndDay(int arrivalDay);

    public override SeatProgress Next()
    {
        if (Scout.FindUnits(Journey.Units) is not { } place)
        {
            return SeatProgress.Stopped(SeatText.UnitsAreApart);
        }

        if (_stepSource == place)
        {
            return SeatProgress.Stopped(SeatText.WayIsBlocked);
        }

        Journey = Journey with { Place = place, WalkedDay = Scout.Map.Day };
        if (Scout.FindAlarm(Journey) is { } contact)
        {
            return SeatProgress.Stopped(SeatScout.AlarmText(contact));
        }

        SeatLand land = new(Scout);
        if (IsGoal(land, field: place))
        {
            return Arrive();
        }

        if (FindStop(land) is { } reason)
        {
            return SeatProgress.Stopped(reason);
        }

        (ArmyHexSprite sprite, TroopSelection units) = SeatUnits.Find(Scout.Map, seat: Scout.Seat, location: place, units: Journey.Units)!.Value;
        SeatWalker walker = SeatWalker.Of(sprite.Army, units: units);
        if (land.FindRoute(place, walker: walker, isGoal: field => IsGoal(land, field: field)) is not { } route || route.Plan(walker) is not { } plan)
        {
            return SeatProgress.Stopped(SeatText.NoKnownWay);
        }

        int arrivalDay = Scout.Map.Day + plan.NightCount;
        Journey = Journey with { ArrivalDay = Journey.ArrivalDay ?? arrivalDay };
        if (arrivalDay > Journey.ArrivalDay + SpareDayCount)
        {
            return SeatProgress.Stopped(Text(SeatText.WayIsLonger, arrivalDay));
        }

        if (plan.TodayCount == 0)
        {
            return EndDay(arrivalDay);
        }

        // Units that pass an own army do it in one move, because a stop there joins the two.
        int stepCount = 1 + route.Steps.TakeWhile(static step => step.IsOccupied).Count();
        _stepSource = place;
        MovePath path = [];
        foreach (SeatRouteStep step in route.Steps.Take(stepCount).Reverse())
        {
            _ = path.Add(new PathStep(step.Place, MoveCost: checked((sbyte)step.Cost)));
        }

        _ = path.Add(new PathStep(place, MoveCost: 0));
        MapCoordinate target = path[0].Location;
        return SeatUnits.IsTaken(Scout, place: target) || !ArmyHexSprite.MoveArmy(sprite, units: units, path: path, mode: ArmyMoveModes.None, force: false)
            ? SeatProgress.Stopped(SeatText.WayIsBlocked)
            : SeatProgress.Running();
    }
}

/// <summary>Walks the part of a journey that fits into this day.</summary>
internal sealed class SeatTravel(SeatScout scout, SeatJourney journey) : SeatMarch(scout)
{
    private bool _hasArrived;

    private protected override SeatJourney Journey { get; set; } = journey;

    public override bool CanBreakOff => true;

    public override void BreakOff() => Scout.Drop(Journey.Units);

    public override SeatProgress Next()
    {
        SeatProgress progress = base.Next();
        if (progress.State == SeatOrderState.Done && !_hasArrived)
        {
            Scout.Keep(Journey);
        }
        else if (progress.State != SeatOrderState.Running)
        {
            Scout.Drop(Journey.Units);
        }

        return progress;
    }

    private protected override string? FindStop(SeatLand land)
    {
        SeatTarget target = Journey.Target;
        return target.Site is not { } number
            ? null
            : Scout.FindSite(number) is not { } site
            ? SeatText.TargetIsGone
            : target.IsOwnerKnown && site.Owner != target.Owner ? SeatText.TargetHasNewOwner : null;
    }

    private protected override bool IsGoal(SeatLand land, MapCoordinate field)
        => Journey.Target.Site is { } number
            ? Scout.FindSite(number) is { } site && SeatUnits.IsArrival(Scout, land: land, site: site, field: field, units: Journey.Units)
            : field == Journey.Target.Place;

    private protected override SeatProgress Arrive()
    {
        _hasArrived = true;
        return SeatProgress.Done(Text(SeatText.Arrived, Journey.Place.X, Journey.Place.Y));
    }

    private protected override SeatProgress EndDay(int arrivalDay) => SeatProgress.Done(Text(SeatText.DayEnds, Journey.Place.X, Journey.Place.Y, arrivalDay));
}

/// <summary>Walks to the field beside a target and attacks it with a fast battle.</summary>
internal sealed class SeatAssault(SeatScout scout, SeatPrey prey, IReadOnlyList<SeatUnit> units, MapCoordinate source) : SeatMarch(scout)
{
    private bool _hasFought;

    private protected override SeatJourney Journey { get; set; } = new()
    {
        Units = units,
        Target = new SeatTarget(prey.Name, Place: prey.Place),
        Place = source,
        KnownArmies = scout.KnownArmies(),
    };

    // A battle goes to its end.
    public override bool CanBreakOff => !_hasFought;

    public override SeatProgress Next()
    {
        if (!_hasFought)
        {
            return base.Next();
        }

        // The battle can leave one unit of the group.
        int aliveCount = Scout.Player.Armies.Sum(army => units.Count(unit => army.Units.FindId(unit.Id) is not null));
        return SeatUnits.FindArmy(Scout.Map, location: prey.Place)?.Army.Player == Scout.Seat
            ? SeatProgress.Done(Text(SeatText.BattleWon, aliveCount, units.Count))
            : aliveCount == 0
            ? SeatProgress.Done(SeatText.BattleLost)
            : !prey.IsThere(Scout) ? SeatProgress.Done(Text(SeatText.BattleWon, aliveCount, units.Count)) : SeatProgress.Stopped(Text(SeatText.BattleWithoutWinner, Scout.NewestBattleReport?.TrimEnd('.') ?? SeatText.BattleWithoutReport));
    }

    private protected override string? FindStop(SeatLand land) => prey.FindChange(Scout);

    private protected override bool IsGoal(SeatLand land, MapCoordinate field) => SeatScout.Distance(field, second: prey.Place) == 1 && (field == Journey.Place || land.IsFree(field));

    private protected override SeatProgress Arrive()
    {
        if (prey.FindChange(Scout) is { } change)
        {
            return SeatProgress.Stopped(change);
        }

        (ArmyHexSprite sprite, TroopSelection selection) = SeatUnits.Find(Scout.Map, seat: Scout.Seat, location: Journey.Place, units: units)!.Value;
        int cost = new SeatLand(Scout).EntryCost(SeatWalker.Of(sprite.Army, units: selection), field: prey.Place);
        if (cost == MovePoints.Impassable || cost > sprite.Army.MovePoints(selection))
        {
            return SeatProgress.Stopped(SeatText.NotEnoughMovement);
        }

        MovePath path = [new PathStep(prey.Place, MoveCost: checked((sbyte)cost)), new PathStep(Journey.Place, MoveCost: 0)];
        if (ArmyHexSprite.CreateArmyCombatMoveTokenEvent(sprite, units: selection, path: path, mode: ArmyMoveModes.None) is not { } move)
        {
            return SeatProgress.Stopped(SeatText.OrderHadNoEffect);
        }

        _hasFought = true;
        move.ChooseCombatType(CombatType.Fast);
        Scout.Map.TokenManager.GetTokenControl(Scout.Seat).AddEvent(move);
        return SeatProgress.Running();
    }

    private protected override SeatProgress EndDay(int arrivalDay) => SeatProgress.Stopped(SeatText.NotEnoughMovement);
}

/// <summary>Walks the next part of each journey and then ends the turn. A journey that stops keeps the turn open.</summary>
internal sealed class SeatTurnEnd(SeatScout scout) : SeatErrand(scout)
{
    private readonly int _day = scout.Map.Day;
    private readonly List<string> _stops = [];
    private Queue<SeatJourney>? _journeys;
    private (SeatTravel Travel, SeatJourney Journey)? _running;
    private bool _hasEnded;

    public override bool CanBreakOff => !_hasEnded;

    public override void BreakOff() => _running?.Travel.BreakOff();

    public override SeatProgress Next()
    {
        if (Scout.Map.CurrentPlayer != Scout.Seat || Scout.Map.Day != _day)
        {
            return SeatProgress.Done();
        }

        if (_hasEnded)
        {
            return SeatProgress.Refused(SeatText.OrderHadNoEffect);
        }

        _journeys ??= new Queue<SeatJourney>([.. TakeJourneys()]);
        while (true)
        {
            if (_running is { } running)
            {
                (SeatOrderState state, string? reason) = running.Travel.Next();
                if (state == SeatOrderState.Running)
                {
                    return SeatProgress.Running();
                }

                _running = null;
                if (state != SeatOrderState.Done)
                {
                    AddStop(running.Journey, reason: reason ?? "");
                }
            }

            if (!_journeys.TryDequeue(out SeatJourney? journey))
            {
                break;
            }

            _running = (new SeatTravel(Scout, journey: journey), journey);
        }

        if (_stops.Count != 0)
        {
            return SeatProgress.Stopped(string.Join(' ', values: _stops));
        }

        _hasEnded = AbilityRules.EndPlayerTurn(Scout.Seat, Scout.Map.Engine);
        return _hasEnded ? SeatProgress.Running() : SeatProgress.Refused(SeatText.OrderHadNoEffect);
    }

    private void AddStop(SeatJourney journey, string reason) => _stops.Add(Text(SeatText.JourneyStopped, journey.Units[0].Name, journey.Target.Name, reason));

    // The seat saw the newest view before it ended the turn, so it knows each army in it. A journey that already
    // stopped goes away, and one whose units went somewhere else has another order.
    private IEnumerable<SeatJourney> TakeJourneys()
    {
        IReadOnlyList<SeatKnownArmy> knownArmies = Scout.KnownArmies();
        foreach (SeatJourney journey in Scout.Journeys.ToArray())
        {
            if (journey.StopReason is not null || Scout.FindUnits(journey.Units) != journey.Place)
            {
                Scout.Drop(journey.Units);
                if (journey is { StopReason: { } reason, IsStopShown: false })
                {
                    AddStop(journey, reason: reason);
                }
            }
            else if (journey.WalkedDay != _day)
            {
                yield return journey with { KnownArmies = knownArmies };
            }
            else
            {
                Scout.Keep(journey with { KnownArmies = knownArmies });
            }
        }
    }
}

/// <summary>What an attack is for: an army, or a site without an army that the seat sees.</summary>
/// <param name="Name">The name that the view shows.</param>
/// <param name="Place">The field that the units attack.</param>
/// <param name="Contact">The number of the army, or null.</param>
/// <param name="Site">The number of the site, or null.</param>
/// <param name="UnitCount">The count of the units that the view showed there.</param>
internal sealed record SeatPrey(string Name, MapCoordinate Place, int? Contact, int? Site, int UnitCount)
{
    public bool IsThere(SeatScout scout)
        => Contact is { } number
            ? scout.FindContact(number) is { IsSeen: true } contact && contact.Place == Place
            : scout.FindSite(Site) is { } site && SeatLand.IsClosed(site, seat: scout.Seat.Index);

    /// <summary>Why this is not the target of the view anymore, or null when it is.</summary>
    public string? FindChange(SeatScout scout)
    {
        if (!IsThere(scout))
        {
            return SeatText.TargetIsGone;
        }

        SeatContact? contact = scout.Contacts.FirstOrDefault(contact => contact.IsSeen && contact.Place == Place);
        return !scout.IsHostile(contact?.Player ?? scout.FindSite(Site)?.Owner)
            ? SeatText.TargetHasTreaty
            : (contact?.Units.Count ?? 0) > UnitCount ? SeatText.TargetIsStronger : null;
    }

    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatPrey does not support identity hashing on the game thread (issue 417).");
}

/// <summary>Finds the units of a seat on the map.</summary>
internal static class SeatUnits
{
    public static ArmyHexSprite? FindArmy(StrategicMap map, MapCoordinate location) => map.MapContainer.GetField(location.X, location.Y, location.MapLevel).FindArmyHexSprite();

    /// <summary>The army at the location and the units in it, or null when one of them is not there.</summary>
    public static (ArmyHexSprite Sprite, TroopSelection Units)? Find(StrategicMap map, PlayerId seat, MapCoordinate location, IReadOnlyList<SeatUnit> units)
    {
        if (FindArmy(map, location: location) is not { } sprite || sprite.Army.Player != seat)
        {
            return null;
        }

        TroopSelection selection = TroopSelection.Of(sprite.Army.Units, selected: sprite.Army.Units.Where(troop => units.Any(unit => unit.Id == troop.UnitId)));
        return selection.Count == units.Count ? (sprite, selection) : null;
    }

    /// <summary>Whether the seat sees somebody on the field, so that a step there is a fight or a talk.</summary>
    public static bool IsTaken(SeatScout scout, MapCoordinate place)
        => scout.IsSeen(place) && scout.Map.MapContainer.GetField(place.X, place.Y, place.MapLevel).GetMoveAction(scout.Seat) is MoveAction.Attack or MoveAction.Negotiate;

    /// <summary>
    /// Whether a journey to the site ends on this field: the site itself when the units can enter it and have room
    /// there, otherwise a field beside it.
    /// </summary>
    public static bool IsArrival(SeatScout scout, SeatLand land, SeatSite site, MapCoordinate field, IReadOnlyList<SeatUnit> units)
    {
        bool isEntered = !SeatLand.IsClosed(site, seat: scout.Seat.Index) && HasRoom(scout, place: site.Place, units: units);
        return isEntered
            ? field == site.Place
            : (land.IsFree(field) || scout.FindUnits(units) == field) && !site.Fields.Contains(field) && site.Fields.Any(part => SeatScout.Distance(part, second: field) == 1);
    }

    /// <summary>
    /// Why the units cannot leave the others of their army, or null: they need the unit that carries them, or they are
    /// that unit and the others stay on a field where they cannot stand.
    /// </summary>
    /// <param name="hasWay">Whether a group that moves like this has a way to the target of the order.</param>
    public static string? CarrierProblem(Army army, TroopSelection units, Func<SeatWalker, bool> hasWay)
    {
        if (army.Transporter(TroopSelection.All(army)) is not { } carrier)
        {
            return null;
        }

        string? problem = units.Contains(carrier)
            ? army.ValidateMoveSelection(units).Contains(carrier) ? null : SeatText.PassengersNeedCarrier
            : !hasWay(SeatWalker.Of(army, units: units)) && hasWay(SeatWalker.Of(army, units: units.Including(carrier))) ? SeatText.NeedsCarrier : null;
        return problem is null ? null : string.Format(CultureInfo.InvariantCulture, format: problem, army.Units.IndexOf(carrier), carrier.GetName());
    }

    private static bool HasRoom(SeatScout scout, MapCoordinate place, IReadOnlyList<SeatUnit> units)
        => FindArmy(scout.Map, location: place) is not { } resident || resident.Army.Player != scout.Seat || units.All(unit => resident.Army.Units.FindId(unit.Id) is not null)
            || (scout.FindUnits(units) is { } location && Find(scout.Map, seat: scout.Seat, location: location, units: units) is { } walking
                && resident.Army.CanCombine(walking.Sprite.Army, units: walking.Units));
}
