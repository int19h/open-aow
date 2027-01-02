using System.Globalization;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;

namespace Aow.Game.Seats;

/// <summary>Where an order is: <see cref="SeatOrderState.Running"/> while the game needs frames for it, or how it ended.</summary>
/// <param name="Reason">What the seat reads about the end, or null.</param>
/// <param name="Kind">What kind of reason stopped it. It has a meaning only with <see cref="SeatOrderState.Stopped"/>.</param>
/// <param name="Contact">The number of the army that stopped it, or null.</param>
internal readonly record struct SeatProgress(SeatOrderState State, string? Reason = null, SeatStopKind Kind = SeatStopKind.Other, int? Contact = null)
{
    public static SeatProgress Running() => new(SeatOrderState.Running);

    public static SeatProgress Done(string? news = null) => new(SeatOrderState.Done, Reason: news);

    public static SeatProgress Stopped(string reason, SeatStopKind kind = SeatStopKind.Other) => new(SeatOrderState.Stopped, Reason: reason, Kind: kind);

    public static SeatProgress Stopped(SeatStop stop) => new(SeatOrderState.Stopped, Reason: stop.Text, Kind: stop.Kind, Contact: stop.Contact);

    /// <summary>The reason of an order that did not end as it was meant.</summary>
    public SeatStop ToStop() => new(Kind, Text: Reason ?? "", Contact: Contact);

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

    /// <summary>
    /// The journey of an order that starts, in the place of the older ones of these units, or the one in the record
    /// when a save interrupted the order. That one knows the armies that the seat knew at the start.
    /// </summary>
    public static SeatJourney TakeJourney(SeatScout scout, IReadOnlyList<SeatUnit> units, SeatTarget target, bool isResumed, bool takesIceRisk = false)
    {
        if (isResumed && scout.FindJourney(units) is { } journey)
        {
            return journey;
        }

        scout.TakeUnits(units);
        return new SeatJourney { Group = new SeatGroup(units), Target = target, Place = scout.FindUnits(units)!.Value, KnownArmies = scout.KnownArmies(), TakesIceRisk = takesIceRisk };
    }

    private protected abstract SeatJourney Journey { get; set; }

    /// <summary>Why the units do not go on, or null. Asked before each step.</summary>
    private protected abstract SeatStop? FindStop(SeatLand land);

    /// <summary>Where the way of these units ends.</summary>
    private protected abstract SeatWayEnd EndOf(SeatLand land, SeatWalker walker);

    private protected abstract SeatProgress Arrive();

    private protected abstract SeatProgress EndDay(int arrivalDay);

    public override SeatProgress Next()
    {
        if (Scout.FindUnits(Journey.Group.Units) is not { } place)
        {
            return SeatProgress.Stopped(SeatText.UnitsAreApart, kind: SeatStopKind.UnitsApart);
        }

        if (_stepSource == place)
        {
            return SeatProgress.Stopped(SeatText.WayIsBlocked, kind: SeatStopKind.WayBlocked);
        }

        Journey = Journey with { Place = place, WalkedDay = Scout.Map.Day };
        if (Scout.FindAlarm(Journey) is { } contact)
        {
            return SeatProgress.Stopped(SeatScout.AlarmStop(contact));
        }

        SeatLand land = new(Scout);
        (ArmyHexSprite sprite, TroopSelection units) = SeatUnits.Find(Scout.Map, seat: Scout.Seat, units: Journey.Group.Units)!.Value;
        SeatWalker walker = SeatWalker.Of(sprite.Army, units: units, takesIceRisk: Journey.TakesIceRisk);
        SeatWayEnd end = EndOf(land, walker: walker);
        bool isThere = end.IsEnd(place);
        SeatWay? found = land.FindWay(place, walker: walker, end: end);

        // Units on ice that can melt go on to an end without it when they have a safe way there.
        if (isThere && end.Entries.Count == 0 && found is not { NeedsRisk: false, IsOver: false })
        {
            return Arrive();
        }

        if (!isThere && FindStop(land) is { } stop)
        {
            return SeatProgress.Stopped(stop);
        }

        if (found is not { Route: var route } way)
        {
            // Armies and hazards go away again. Without them the land itself says whether there is a way.
            IReadOnlyList<MapCoordinate> ends = Scout.FindSite(Journey.Target.Site)?.Fields ?? [Journey.Target.Place];
            return SeatProgress.Stopped(land.HasWay(place, walker: walker, isGoal: field => ends.Any(end => SeatScout.Distance(end, second: field) <= 1))
                ? new SeatStop(SeatStopKind.WayBlocked, Text: SeatText.WayIsBlocked)
                : new SeatStop(SeatStopKind.NoWay, Text: SeatText.NoKnownWay));
        }

        if (SeatIceRules.ProblemOf(Scout, army: sprite.Army, group: units, way: way) is { } problem)
        {
            return SeatProgress.Stopped(problem, kind: SeatStopKind.Ice);
        }

        // Units that stand beside their target can still have a better field for the night than the one under them.
        if (way.IsOver)
        {
            return Arrive();
        }

        if (isThere && FindStop(land) is { } news)
        {
            return SeatProgress.Stopped(news);
        }

        // An own army stands on each field where a day can end.
        if (route.Plan(walker) is not { } plan)
        {
            return SeatProgress.Stopped(SeatText.WayIsBlocked, kind: SeatStopKind.WayBlocked);
        }

        int arrivalDay = Scout.Map.Day + plan.NightCount;
        Journey = Journey with { ArrivalDay = Journey.ArrivalDay ?? arrivalDay };
        if (arrivalDay > Journey.ArrivalDay + SpareDayCount)
        {
            return SeatProgress.Stopped(Text(SeatText.WayIsLonger, arrivalDay), kind: SeatStopKind.WayLonger);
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

        // A save at any moment of the step finds the journey in the record.
        Journey = Journey with { IsUnderWay = true };
        Scout.Keep(Journey);
        return SeatUnits.IsTaken(Scout, place: target) || !ArmyHexSprite.MoveArmy(sprite, units: units, path: path, mode: ArmyMoveModes.None, force: false)
            ? SeatProgress.Stopped(SeatText.WayIsBlocked, kind: SeatStopKind.WayBlocked)
            : SeatProgress.Running();
    }
}

/// <summary>Walks the part of a journey that fits into this day.</summary>
internal sealed class SeatTravel(SeatScout scout, SeatJourney journey) : SeatMarch(scout)
{
    private protected override SeatJourney Journey { get; set; } = journey;

    public override bool CanBreakOff => true;

    public override void BreakOff() => Scout.Drop(Journey.Group.Units);

    /// <summary>Whether the units reached the target.</summary>
    public bool HasArrived { get; private set; }

    /// <summary>The journey as the last step left it.</summary>
    public SeatJourney LatestJourney => Journey;

    /// <summary>The journey for the record after <see cref="Next"/> stopped it.</summary>
    public SeatJourney StoppedJourney(SeatStop stop) => Journey with { IsUnderWay = false, StopReason = stop.Text, StopContact = stop.Contact, StopEnd = "", IsStopShown = false };

    public override SeatProgress Next()
    {
        SeatProgress progress = base.Next();
        if (progress.State == SeatOrderState.Done && !HasArrived)
        {
            Scout.Keep(Journey with { IsUnderWay = false });
        }
        else if (progress.State != SeatOrderState.Running)
        {
            Scout.Drop(Journey.Group.Units);
        }

        return progress;
    }

    private protected override SeatStop? FindStop(SeatLand land)
    {
        SeatTarget target = Journey.Target;
        return target.Site is not { } number
            ? target.Bag is { } bag && Scout.FindBag(bag) is null ? new SeatStop(SeatStopKind.PlaceGone, Text: SeatText.TargetIsGone) : null
            : Scout.FindSite(number) is not { } site
            ? new SeatStop(SeatStopKind.PlaceGone, Text: SeatText.TargetIsGone)
            : SeatGoals.FindEnd(Scout, journey: Journey) is { } end
            ? end
            : target.IsOwnerKnown && site.Owner != target.Owner && (Journey.Goal is null || site.Owner != Scout.Seat.Index)
            ? new SeatStop(SeatStopKind.NewOwner, Text: SeatText.TargetHasNewOwner)
            : Journey.Goal is null ? null : SeatGoals.FindStop(Scout, journey: Journey);
    }

    private protected override SeatWayEnd EndOf(SeatLand land, SeatWalker walker)
        => SeatWayEnd.At(Scout, land: land, target: Journey.Target, units: Journey.Group.Units, walker: walker, isTaken: Journey.Goal?.Kind == SeatGoalKind.Take);

    private protected override SeatProgress Arrive()
    {
        HasArrived = true;
        return SeatProgress.Done(ArrivalText(Journey.Place));
    }

    public static string ArrivalText(MapCoordinate place) => Text(SeatText.Arrived, place.X, place.Y);

    private protected override SeatProgress EndDay(int arrivalDay) => SeatProgress.Done(Text(SeatText.DayEnds, Journey.Place.X, Journey.Place.Y, arrivalDay));
}

/// <summary>Walks to the field beside a target today and then gives one command that takes the units onto the field of the target.</summary>
internal abstract class SeatApproach(SeatScout scout, MapCoordinate target, SeatJourney journey) : SeatMarch(scout)
{
    private protected override SeatJourney Journey { get; set; } = journey;

    /// <summary>Gives the command from the field beside the target.</summary>
    /// <param name="cost">What the last step costs.</param>
    private protected abstract SeatProgress Act(ArmyHexSprite sprite, TroopSelection units, int cost);

    private protected override SeatWayEnd EndOf(SeatLand land, SeatWalker walker) => SeatWayEnd.Beside(land, source: Journey.Place, target: target);

    private protected override SeatProgress EndDay(int arrivalDay) => SeatProgress.Stopped(SeatText.NotEnoughMovement, kind: SeatStopKind.Movement);

    private protected override SeatProgress Arrive()
    {
        SeatLand land = new(Scout);
        if (FindStop(land) is { } change)
        {
            return SeatProgress.Stopped(change);
        }

        (ArmyHexSprite sprite, TroopSelection selection) = SeatUnits.Find(Scout.Map, seat: Scout.Seat, units: Journey.Group.Units)!.Value;
        int cost = land.EntryCost(SeatWalker.Of(sprite.Army, units: selection), field: target);
        return cost == MovePoints.Impassable
            ? SeatProgress.Stopped(SeatText.NoDirectStep, kind: SeatStopKind.NoWay)
            : cost > sprite.Army.MovePoints(selection)
            ? SeatProgress.Stopped(SeatText.NotEnoughMovement, kind: SeatStopKind.Movement)
            : Act(sprite, units: selection, cost: cost);
    }
}

/// <summary>Walks to the field beside a target and attacks it with a fast battle.</summary>
internal sealed class SeatAssault(SeatScout scout, SeatPrey prey, SeatJourney journey) : SeatApproach(scout, target: prey.Place, journey: journey)
{
    private bool _hasFought;

    public SeatJourney LatestJourney => Journey;

    // A battle goes to its end.
    public override bool CanBreakOff => !_hasFought;

    public override SeatProgress Next() => _hasFought ? prey.FindOutcome(Scout, units: Journey.Group.Units) ?? UnreportedOutcome() : base.Next();

    // The game took the command, and the event list of the seat has no battle for it.
    private SeatProgress UnreportedOutcome()
        => prey.IsThere(Scout)
            ? SeatProgress.Stopped(Text(SeatText.BattleWithoutWinner, SeatText.BattleWithoutReport), kind: SeatStopKind.BattleWithoutWinner)
            : SeatProgress.Done(Text(SeatText.BattleWon, Scout.CountAlive(Journey.Group.Units), Journey.Group.Units.Count));

    private protected override SeatStop? FindStop(SeatLand land) => prey.FindChange(Scout);

    private protected override SeatProgress Act(ArmyHexSprite sprite, TroopSelection units, int cost)
    {
        MovePath path = [new PathStep(prey.Place, MoveCost: checked((sbyte)cost)), new PathStep(Journey.Place, MoveCost: 0)];
        if (ArmyHexSprite.CreateArmyCombatMoveTokenEvent(sprite, units: units, path: path, mode: ArmyMoveModes.None) is not { } move)
        {
            return SeatProgress.Stopped(SeatText.OrderHadNoEffect);
        }

        _hasFought = true;
        move.ChooseCombatType(CombatType.Fast);
        Scout.Map.TokenManager.GetTokenControl(Scout.Seat).AddEvent(move);
        return SeatProgress.Running();
    }
}

/// <summary>
/// Walks the next part of each journey and then ends the turn. A journey that stops keeps the turn open. Everything
/// that the end of a turn needs is in the record, so it goes on after a load.
/// </summary>
internal sealed class SeatTurnEnd(SeatScout scout, bool isResumed) : SeatErrand(scout)
{
    private readonly int _day = scout.Map.Day;
    private bool _isPrepared = isResumed;
    private SeatErrand? _walk;
    private bool _hasEnded;

    // A journey that walks now rests where it is and keeps its target (SeatScout.RestWalkers).
    public override bool CanBreakOff => !_hasEnded;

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

        if (!_isPrepared)
        {
            _isPrepared = true;
            PrepareJourneys();
        }

        while (true)
        {
            if (_walk is { } walk)
            {
                SeatProgress progress = walk.Next();
                if (progress.State == SeatOrderState.Running)
                {
                    return progress;
                }

                _walk = null;
                FinishWalk(walk, progress: progress);
            }

            // The group of a goal is smaller after a battle.
            Scout.PlaceJourneys();

            if (Scout.Journeys.FirstOrDefault(journey => journey.StopReason is null && (journey.IsUnderWay || journey.WalkedDay != _day)) is not { } next)
            {
                break;
            }

            if (next.Goal is null)
            {
                _walk = new SeatTravel(Scout, journey: next);
            }
            else if (next.Goal.Prey?.FindOutcome(Scout, units: next.Group.Units) is { } outcome)
            {
                FinishAssault(next, progress: outcome);
            }
            else
            {
                _walk = SeatGoals.Plan(Scout, journey: next);
            }
        }

        SeatJourney[] stopped = [.. Scout.Journeys.Where(static journey => journey is { StopReason: not null, IsStopShown: false, IsStopReported: false })];
        foreach (SeatJourney journey in stopped)
        {
            Scout.Keep(journey with { IsStopReported = true });
        }

        string[] texts = [.. stopped.Select(static journey => Text(SeatText.JourneyStopped, journey.Group.Units[0].Name, journey.Target.Name, journey.StopText!)), .. Scout.ReportEndedGoals()];
        if (texts.Length != 0)
        {
            return SeatProgress.Stopped(string.Join(' ', values: texts));
        }

        _hasEnded = AbilityRules.EndPlayerTurn(Scout.Seat, Scout.Map.Engine);
        return _hasEnded ? SeatProgress.Running() : SeatProgress.Refused(SeatText.OrderHadNoEffect);
    }

    private void FinishWalk(SeatErrand walk, SeatProgress progress)
    {
        switch (walk)
        {
            case SeatAssault assault:
                FinishAssault(assault.LatestJourney, progress: progress);
                break;
            case SeatTravel { LatestJourney.Goal: null } travel:
                if (progress.State != SeatOrderState.Done)
                {
                    Scout.Keep(travel.StoppedJourney(progress.ToStop()));
                }

                break;
            case SeatTravel { LatestJourney: var journey } travel:
                if (progress.State != SeatOrderState.Done)
                {
                    SeatGoals.Stop(Scout, journey: journey, stop: progress.ToStop());
                }
                else if (travel.HasArrived)
                {
                    SeatGoals.Arrive(Scout, journey: journey);
                }

                break;
            default:
                throw new InvalidOperationException($"{walk.GetType().Name} is no walk of the end of a turn.");
        }
    }

    // A won battle leaves the group beside the next army of the place or in the place, and the goal looks again.
    private void FinishAssault(SeatJourney journey, SeatProgress progress)
    {
        if (progress.State == SeatOrderState.Done)
        {
            Scout.Keep(journey with { IsUnderWay = false, WalkedDay = null, Goal = journey.Goal! with { Prey = null } });
        }
        else
        {
            SeatGoals.Stop(Scout, journey: journey, stop: progress.ToStop());
        }
    }

    // The seat saw the newest view before it ended the turn, so it knows each army in it. A stop that the view told
    // is over.
    private void PrepareJourneys()
    {
        IReadOnlyList<SeatKnownArmy> knownArmies = Scout.KnownArmies();
        foreach (SeatJourney journey in Scout.Journeys.ToArray())
        {
            if (journey is { StopReason: not null, IsStopShown: false })
            {
                continue;
            }

            if (journey.Goal is not null)
            {
                Scout.Keep(SeatGoals.Renew(journey) with { KnownArmies = knownArmies });
            }
            else if (journey.StopReason is not null)
            {
                Scout.Drop(journey.Group.Units);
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
/// <param name="AfterEvent">The newest entry of the event list before the attack, or null for the one before the order.</param>
public sealed record SeatPrey(string Name, MapCoordinate Place, int? Contact, int? Site, int UnitCount, int? AfterEvent = null)
{
    internal bool IsThere(SeatScout scout)
        => Contact is { } number
            ? scout.FindContact(number) is { IsSeen: true } contact && contact.Place == Place
            : scout.FindSite(Site) is { } site && SeatLand.IsClosed(site, seat: scout.Seat.Index);

    /// <summary>
    /// How the attack of these units ended, or null when it shows no end: nobody fought since the order started, or the
    /// winners did not enter the place yet.
    /// </summary>
    internal SeatProgress? FindOutcome(SeatScout scout, IReadOnlyList<SeatUnit> units)
    {
        int aliveCount = scout.CountAlive(units);
        if (SeatUnits.FindArmy(scout.Map, location: Place)?.Army.Player == scout.Seat)
        {
            return Won();
        }

        CombatEventLog? battle = scout.FindBattle(Place, units: units, afterEvent: AfterEvent ?? scout.OrderEvent);
        return battle is null || battle.Logbook.FinalData.CombatResult is (int)CombatResult.NoDefenders
            ? null
            : aliveCount == 0
            ? SeatProgress.Done(SeatText.BattleLost)
            : IsThere(scout)
            ? SeatProgress.Stopped(
                Format(SeatText.BattleWithoutWinner, battle.GetText().TrimEnd('.')),
                kind: battle.Logbook.FinalData.CombatResult is (int)CombatResult.CannotBreachWall ? SeatStopKind.Wall : SeatStopKind.BattleWithoutWinner)
            : Won();

        SeatProgress Won() => SeatProgress.Done(Format(SeatText.BattleWon, aliveCount, units.Count));

        static string Format(string text, params object[] arguments) => string.Format(CultureInfo.InvariantCulture, format: text, args: arguments);
    }

    /// <summary>Why this is not the target of the view anymore, or null when it is.</summary>
    internal SeatStop? FindChange(SeatScout scout)
    {
        if (!IsThere(scout))
        {
            return new SeatStop(SeatStopKind.PreyGone, Text: SeatText.TargetIsGone);
        }

        SeatContact? contact = scout.Contacts.FirstOrDefault(contact => contact.IsSeen && contact.Place == Place);
        return !scout.IsHostile(contact?.Player ?? scout.FindSite(Site)?.Owner)
            ? new SeatStop(SeatStopKind.Treaty, Text: SeatText.TargetHasTreaty)
            : (contact?.Units.Count ?? 0) > UnitCount ? new SeatStop(SeatStopKind.Stronger, Text: SeatText.TargetIsStronger) : null;
    }

    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatPrey does not support identity hashing on the game thread (issue 417).");
}

/// <summary>Finds the units of a seat on the map.</summary>
internal static class SeatUnits
{
    public static ArmyHexSprite? FindArmy(StrategicMap map, MapCoordinate location) => map.MapContainer.GetField(location.X, location.Y, location.MapLevel).FindArmyHexSprite();

    /// <summary>
    /// The army of the seat that holds all of the units, or null when they are not together. A save in the middle of a
    /// step can put them on another field beside their army (deviations.md section 220), so only their ids find them.
    /// </summary>
    public static (ArmyHexSprite Sprite, TroopSelection Units)? Find(StrategicMap map, PlayerId seat, IReadOnlyCollection<SeatUnit> units)
    {
        foreach (Army army in map.Players[seat].Armies)
        {
            TroopSelection selection = TroopSelection.Of(army.Units, selected: army.Units.Where(troop => units.Any(unit => unit.Id == troop.UnitId)));
            if (selection.Count == units.Count && army.FindArmyHexSprite() is { } sprite)
            {
                return (sprite, selection);
            }
        }

        return null;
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

    /// <summary>The problem of the carrier for an order that brings the units beside a target and then onto its field.</summary>
    public static string? ApproachProblem(SeatScout scout, Army army, TroopSelection units, MapCoordinate target)
    {
        SeatLand land = new(scout);
        MapCoordinate source = army.Location;
        return CarrierProblem(army, units: units, hasWay: walker => land.EntryCost(walker, field: target) != MovePoints.Impassable
            && land.HasRoute(source, walker: walker, isGoal: SeatWayEnd.Beside(land, source: source, target: target).IsEnd));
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
            || (Find(scout.Map, seat: scout.Seat, units: units) is { } walking
                && resident.Army.CanCombine(walking.Sprite.Army, units: walking.Units));
}
