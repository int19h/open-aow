using Aow.Game.Magic.Abilities;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;

namespace Aow.Game.Seats;

/// <summary>
/// The land as one seat knows it, for path searches. The search follows the rules of the game for a move that the
/// player clicks, and it reads only what <see cref="SeatScout"/> saw and where the own armies stand. The land is valid
/// until something moves.
/// </summary>
internal sealed class SeatLand
{
    // A cost is a signed byte, so a ring of this many lists holds every open field of a search.
    private const int RingSize = sbyte.MaxValue + 1;

    private readonly SeatGround[] _ground;
    private readonly SeatScout _scout;
    private readonly int _day;
    private readonly Standing[] _standings;
    private readonly ILookup<int, FieldLink> _links;
    private readonly int _width;
    private readonly int _height;
    private readonly int _levelSize;

    // The state of the running search. A node counts as reached only when its mark is the number of the search. A node is
    // a field, and for units that freeze the water also the side from which they came. They freeze the fields around the one
    // that they leave, so the side tells where the new ice is. The node of a side is the field plus so many maps.
    private int[] _marks;
    private int[] _costs;
    private int[] _origins;
    private readonly Dictionary<int, int> _firstNodes = [];
    private readonly List<int>[] _ring = [.. Enumerable.Range(0, count: RingSize).Select(static _ => new List<int>())];
    private int _mark;
    private bool[]? _edges;

    public SeatLand(SeatScout scout)
    {
        _scout = scout;
        _day = scout.Map.Day;
        _width = scout.Map.MapContainer.Width;
        _height = scout.Map.MapContainer.Height;
        _levelSize = _width * _height;
        int levelCount = scout.Map.MapContainer.LevelCount;
        _ground = new SeatGround[_levelSize * levelCount];
        for (int level = 0; level < levelCount; level++)
        {
            scout.GroundOf(level).CopyTo(_ground.AsSpan(_levelSize * level));
        }

        _standings = new Standing[_ground.Length];
        _marks = new int[_ground.Length];
        _costs = new int[_ground.Length];
        _origins = new int[_ground.Length];
        _links = scout.Links.ToLookup(link => IndexOf(link.Source));
        foreach (SeatSite site in scout.Sites.Where(site => IsClosed(site, seat: scout.Seat.Index)))
        {
            foreach (MapCoordinate field in site.Fields.Where(IsOnMap))
            {
                _standings[IndexOf(field)] = Standing.Closed;
            }
        }

        foreach (SeatContact contact in scout.Contacts.Where(static contact => !contact.HasLeft))
        {
            _standings[IndexOf(contact.Place)] = Standing.Closed;
        }

        foreach (Army army in scout.Player.Armies)
        {
            if (army.FindArmyHexSprite() is not null)
            {
                _standings[IndexOf(army.Location)] = army.Transporter(TroopSelection.All(army)) is null ? Standing.OwnArmy : Standing.OwnTransport;
            }
        }
    }

    // What stands on a field as far as the seat knows.
    private enum Standing : byte
    {
        Free,
        OwnArmy,
        OwnTransport,
        Closed,
    }

    /// <summary>Whether an army of the seat enters the site only with a fight or a talk.</summary>
    public static bool IsClosed(SeatSite site, int seat) => site is { IsGuarded: true, IsRazed: false } && site.Owner != seat;

    public bool IsOnMap(MapCoordinate field) => field.X >= 0 && field.Y >= 0 && field.X < _width && field.Y < _height;

    /// <summary>Whether an army can end its day here. Two own armies on one field become one, so an own army closes the field too.</summary>
    public bool IsFree(MapCoordinate field) => IsOnMap(field) && _standings[IndexOf(field)] == Standing.Free;

    /// <summary>Whether the seat never saw one of the fields beside this one. The border of the map does not count, because nobody enters it.</summary>
    public bool IsEdgeOfKnownLand(MapCoordinate field) => (_edges ??= FindEdges())[IndexOf(field)];

    /// <summary>The fields around one, clockwise from north.</summary>
    public IEnumerable<MapCoordinate> NeighborsOf(MapCoordinate field)
        => Enumerable.Range(1, count: HexGeometry.NeighborCount)
            .Select(number => HexGeometry.CenterHexNumberToHex(field.X, field.Y, hexNumber: number))
            .Select(neighbor => new MapCoordinate(neighbor.X, Y: neighbor.Y, MapLevel: field.MapLevel))
            .Where(IsOnMap);

    /// <summary>The movement that the walker pays to enter a field, whoever stands there, or <see cref="MovePoints.Impassable"/>.</summary>
    public int EntryCost(SeatWalker walker, MapCoordinate field) => walker.CostOf(_ground[IndexOf(field)]);

    /// <summary>
    /// Goes through the fields that the walker reaches, the cheapest first. Fields of the same cost come in the same
    /// order each time.
    /// </summary>
    /// <param name="ignoresArmies">Whether the walker passes everything that stands or lies on the land. A foreign army can fight its way.</param>
    /// <param name="visit">Gets each field and its cost, and returns whether the search goes on.</param>
    public void Search(MapCoordinate source, SeatWalker walker, int maximumCost, bool ignoresArmies, Func<MapCoordinate, int, bool> visit)
    {
        if (walker.FreezesWater && _marks.Length == _ground.Length)
        {
            int count = _ground.Length * (HexGeometry.NeighborCount + 1);
            (_marks, _costs, _origins) = (new int[count], new int[count], new int[count]);
        }

        _mark++;
        _firstNodes.Clear();
        foreach (List<int> fields in _ring)
        {
            fields.Clear();
        }

        int openCount = 0;
        int start = IndexOf(source);
        Open(start, origin: start, cost: 0);
        for (int cost = 0; openCount != 0 && cost <= maximumCost; cost++)
        {
            List<int> fields = _ring[cost % RingSize];

            // A way that costs nothing adds to the list that is read.
            for (int i = 0; i < fields.Count; i++)
            {
                int node = fields[i];
                openCount--;
                if (_costs[node] != cost)
                {
                    continue;
                }

                // The visitor sees a field once, on its cheapest way.
                MapCoordinate place = PlaceOf(node % _ground.Length);
                if ((!walker.FreezesWater || _firstNodes.TryAdd(node % _ground.Length, value: node)) && !visit(place, cost))
                {
                    return;
                }

                _costs[node] = ~cost;
                OpenNeighbors(node, place: place, cost: cost);
            }

            fields.Clear();
        }

        void Open(int field, int origin, int cost)
        {
            if (_marks[field] == _mark && (_costs[field] < 0 || _costs[field] <= cost))
            {
                return;
            }

            _marks[field] = _mark;
            _costs[field] = cost;
            _origins[field] = origin;
            _ring[cost % RingSize].Add(field);
            openCount++;
        }

        void OpenNeighbors(int node, MapCoordinate place, int cost)
        {
            int side = node / _ground.Length;
            MapCoordinate? left = side == 0 ? null : NeighborOf(place, number: side);
            ReadOnlySpan<XYTableEntry> steps = HexGeometry.HexNumberToXYTable[place.X & 1].AsSpan()[1..(HexGeometry.NeighborCount + 1)];
            for (int number = 1; number <= steps.Length; number++)
            {
                XYTableEntry step = steps[number - 1];
                int x = place.X + step.X, y = place.Y + step.Y;
                if (x >= 0 && y >= 0 && x < _width && y < _height)
                {
                    Enter((place.MapLevel * _levelSize) + (y * _width) + x, isFree: false, number: number);
                }
            }

            foreach (FieldLink link in _links[node % _ground.Length])
            {
                Enter(IndexOf(link.Target), isFree: link.IsFree, number: 0);
            }

            void Enter(int target, bool isFree, int number)
            {
                SeatGround ground = _ground[target];
                if (walker.AvoidsMagicIce && ground.IsMagicIce)
                {
                    return;
                }

                int step = walker.CostOf(ground);
                if (step == MovePoints.Impassable && left is { } frozen && ground.Frozen is { } ice && SeatScout.Distance(frozen, second: PlaceOf(target)) == 1)
                {
                    step = walker.CostOf(ice);
                }

                if (step == MovePoints.Impassable || (!ignoresArmies && walker.IsHarmedOn(ground)))
                {
                    return;
                }

                if (!ignoresArmies)
                {
                    switch (_standings[target])
                    {
                        case Standing.Closed:
                        case Standing.OwnTransport when !walker.IsTransport:
                            return;
                        case Standing.Free:
                        case Standing.OwnArmy:
                        case Standing.OwnTransport:
                        default:
                            break;
                    }
                }

                int targetSide = walker.FreezesWater && number != 0 ? ((number + (HexGeometry.NeighborCount / 2) - 1) % HexGeometry.NeighborCount) + 1 : 0;
                Open(target + (targetSide * _ground.Length), origin: node, cost: cost + (isFree ? 0 : step));
            }
        }
    }

    /// <summary>The way to the last field that <see cref="Search"/> gave to its visitor.</summary>
    public SeatRoute RouteTo(MapCoordinate target)
    {
        List<SeatRouteStep> steps = [];
        int node = _firstNodes.GetValueOrDefault(IndexOf(target), defaultValue: IndexOf(target));
        while (_origins[node] != node)
        {
            int origin = _origins[node], field = node % _ground.Length;
            steps.Add(new SeatRouteStep(PlaceOf(field), Cost: CostOf(node) - CostOf(origin), IsOccupied: _standings[field] != Standing.Free));
            node = origin;
        }

        steps.Reverse();
        MapCoordinate source = PlaceOf(node % _ground.Length);
        return new SeatRoute(source, Steps: steps, IsSafeNight: IsSafeNight);

        int CostOf(int index) => _costs[index] < 0 ? ~_costs[index] : _costs[index];
    }

    /// <summary>
    /// The way of a group to its end, or null without one. Every text and every order takes its way from here, so they agree
    /// about the day, the fields and the risk. It is the cheapest way. When a day of it can end on ice that melts under the
    /// walker, a way takes its place that ends beside the ice, or else one around all magic ice.
    /// </summary>
    /// <param name="cheapest">The cheapest way when the caller has it from a search for several ends, or null.</param>
    public SeatWay? FindWay(MapCoordinate source, SeatWalker walker, SeatWayEnd end, SeatRoute? cheapest = null)
    {
        if ((cheapest ?? FindCheapestRoute(source, walker: walker, isGoal: end.IsEnd)) is not { } route)
        {
            return null;
        }

        SeatRoute first = WithEntry(route, walker: walker, fields: end.Entries);
        if (first.FindUnsafeNight(walker) is not { } night)
        {
            return new SeatWay(first, UnsafeNight: null);
        }

        foreach ((SeatWalker other, Predicate<MapCoordinate> isEnd) in new (SeatWalker, Predicate<MapCoordinate>)[] { (walker, field => end.IsEnd(field) && !_ground[IndexOf(field)].IsMagicIce), (walker.AroundMagicIce(), end.IsEnd) })
        {
            if (FindCheapestRoute(source, walker: other, isGoal: isEnd) is { } detour && WithEntry(detour, walker: walker, fields: end.Entries) is var way
                && way.FindUnsafeNight(walker) is null && way.Plan(walker) is { } plan && (!end.IsToday || plan.NightCount == 0))
            {
                return new SeatWay(way, UnsafeNight: null);
            }
        }

        return new SeatWay(first, UnsafeNight: night);
    }

    /// <summary>Whether the walker has a way to a field that fits, past the armies that stand in between.</summary>
    public bool HasRoute(MapCoordinate source, SeatWalker walker, Predicate<MapCoordinate> isGoal) => FindCheapestRoute(source, walker: walker, isGoal: isGoal) is not null;

    // The route with the step onto the field that the units attack or talk to, or the same route without such a field.
    private SeatRoute WithEntry(SeatRoute route, SeatWalker walker, IEnumerable<MapCoordinate> fields)
        => fields.Where(field => IsOnMap(field) && SeatScout.Distance(field, second: route.Target) == 1).Select(field => (Place: field, Cost: EntryCost(walker, field: field)))
            .Where(static entry => entry.Cost != MovePoints.Impassable).OrderBy(static entry => entry.Cost).Take(1).ToArray() is [var entry]
                ? route with { Steps = [.. route.Steps, new SeatRouteStep(entry.Place, Cost: entry.Cost, IsOccupied: false, IsContested: true)] }
                : route;

    /// <summary>Whether ice is there through the night of a day that is so many days from now. Nobody knows the time of ice that the seat did not make.</summary>
    private bool IsSafeNight(MapCoordinate place, int nightCount)
        => !_ground[IndexOf(place)].IsMagicIce || place.MapLevel != 0 || (_scout.FindIceMeltDay(place) is { } meltDay && meltDay > _day + nightCount + 1);

    private SeatRoute? FindCheapestRoute(MapCoordinate source, SeatWalker walker, Predicate<MapCoordinate> isGoal)
    {
        MapCoordinate? goal = null;
        Search(source, walker: walker, maximumCost: int.MaxValue - RingSize, ignoresArmies: false, visit: (field, _) =>
        {
            goal = isGoal(field) ? field : null;
            return goal is null;
        });
        return goal is { } reached ? RouteTo(reached) : null;
    }

    /// <summary>Whether the land itself has a way to a field that fits. Armies and hazards on it do not count, because they go away again.</summary>
    public bool HasWay(MapCoordinate source, SeatWalker walker, Predicate<MapCoordinate> isGoal)
    {
        bool isFound = false;
        Search(source, walker: walker, maximumCost: int.MaxValue - RingSize, ignoresArmies: true, visit: (field, _) =>
        {
            isFound = isGoal(field);
            return !isFound;
        });
        return isFound;
    }

    private bool[] FindEdges()
    {
        bool[] result = new bool[_ground.Length];
        for (int i = 0; i < _ground.Length; i++)
        {
            MapCoordinate place = PlaceOf(i);
            if (!_ground[i].IsKnown && place.X >= MapLevel.BorderWidth && place.Y >= MapLevel.BorderWidth && place.X < _width - MapLevel.BorderWidth && place.Y < _height - MapLevel.BorderWidth)
            {
                foreach (MapCoordinate neighbor in NeighborsOf(place))
                {
                    result[IndexOf(neighbor)] = true;
                }
            }
        }

        return result;
    }

    private static MapCoordinate NeighborOf(MapCoordinate field, int number)
        => HexGeometry.CenterHexNumberToHex(field.X, field.Y, hexNumber: number) is var (x, y) ? new MapCoordinate(x, Y: y, MapLevel: field.MapLevel) : default;

    private int IndexOf(MapCoordinate field) => (field.MapLevel * _levelSize) + (field.Y * _width) + field.X;

    private MapCoordinate PlaceOf(int field) => new(field % _levelSize % _width, Y: field % _levelSize / _width, MapLevel: field / _levelSize);
}

/// <summary>How a group moves: the movement for today and for a day, and what each ground costs.</summary>
internal sealed class SeatWalker
{
    private readonly MovePointTable _table;
    private readonly FieldHazards _harm;

    private SeatWalker(in MovePointTable table, FieldHazards harm)
    {
        _table = table;
        _harm = harm;
    }

    private SeatWalker(in MovePointTable table, IReadOnlyCollection<Troop> harmedUnits)
        : this(in table, harm: Enum.GetValues<FieldHazards>().Where(hazard => harmedUnits.Any(troop => SeatGround.Harms(hazard, troop: troop))).Aggregate(FieldHazards.None, func: static (harm, hazard) => harm | hazard))
    {
    }

    public int PointsToday { get; private init; }

    public int PointsEachDay { get; private init; }

    public bool IsTransport { get; private init; }

    /// <summary>Whether one of the units freezes the water around each field that it leaves.</summary>
    public bool FreezesWater { get; private init; }

    /// <summary>Whether a night on melting ice costs the walker no unit, or the seat takes that risk. The ice under a unit that freezes water does not melt while it lives.</summary>
    public bool IsSafeOnIce { get; private init; } = true;

    /// <summary>Whether the search goes around magic ice.</summary>
    public bool AvoidsMagicIce { get; private init; }

    /// <summary>Units of an own army.</summary>
    /// <param name="takesIceRisk">Whether the seat said that a day can end on magic ice that melts under the units.</param>
    public static SeatWalker Of(Army army, TroopSelection units, bool takesIceRisk = false)
    {
        MovePointTable table = army.CreateMovePointTable(units);
        bool freezesWater = SeatIceRules.FindFrostWalker(army, units: units) is not null;
        return new SeatWalker(in table, harmedUnits: [.. units])
        {
            FreezesWater = freezesWater,
            IsSafeOnIce = takesIceRisk || freezesWater || (army.Transporter(units) is { } carrier && SeatIceRules.StandsOnWater(carrier)) || units.All(SeatIceRules.StandsOnWater),
            PointsToday = army.MovePoints(units),
            PointsEachDay = army.Moves(units),
            IsTransport = army.Transporter(units) is not null,
        };
    }

    /// <summary>The same walker for a search around magic ice.</summary>
    public SeatWalker AroundMagicIce() => Copy(isSafeOnIce: IsSafeOnIce, avoidsMagicIce: true);

    /// <summary>The same walker when the seat takes the risk of a night on melting ice.</summary>
    public SeatWalker TakingIceRisk() => Copy(isSafeOnIce: true, avoidsMagicIce: AvoidsMagicIce);

    private SeatWalker Copy(bool isSafeOnIce, bool avoidsMagicIce)
        => new(in _table, harm: _harm) { PointsToday = PointsToday, PointsEachDay = PointsEachDay, IsTransport = IsTransport, FreezesWater = FreezesWater, IsSafeOnIce = isSafeOnIce, AvoidsMagicIce = avoidsMagicIce };

    /// <summary>A foreign army as the seat saw it. Hazards do not hold it up here, because the seat does not know that they do.</summary>
    public static SeatWalker Of(SeatContact contact)
    {
        MovePointTable table = MovementTables.MovePointTables[(int)contact.Units[0].MoveTypes];
        foreach (SeatContactUnit unit in contact.Units.Skip(1))
        {
            table.Maximize(in MovementTables.MovePointTables.ItemRef((int)unit.MoveTypes));
        }

        int points = contact.Units.Min(static unit => unit.Moves);
        return new SeatWalker(in table, harmedUnits: []) { PointsToday = points, PointsEachDay = points };
    }

    /// <summary>The movement for a step onto this ground. No day has enough for a dearer one.</summary>
    public int CostOf(SeatGround ground)
        => ground.IsKnown && _table.CostOf(ground.Terrain, overlayIndex: ground.OverlayIndex) is var cost && cost <= PointsEachDay ? cost : MovePoints.Impassable;

    public bool IsHarmedOn(SeatGround ground) => (ground.Hazards & _harm) != FieldHazards.None;
}

/// <summary>A field that a route enters.</summary>
/// <param name="IsOccupied">Whether an own army stands there. Units pass it and do not stop.</param>
/// <param name="IsContested">Whether the step is a fight or a talk. Nobody knows whether the units get in, so their day can also end on the field before it.</param>
internal readonly record struct SeatRouteStep(MapCoordinate Place, int Cost, bool IsOccupied, bool IsContested = false);

/// <summary>Where a way ends.</summary>
/// <param name="isEnd">Whether the units stop on the field.</param>
/// <param name="entries">The fields that the units attack or talk to from there, or none for a way that only arrives.</param>
/// <param name="isToday">Whether the order is over with this day.</param>
internal sealed class SeatWayEnd(Predicate<MapCoordinate> isEnd, IReadOnlyList<MapCoordinate> entries, bool isToday = false)
{
    public Predicate<MapCoordinate> IsEnd => isEnd;

    public IReadOnlyList<MapCoordinate> Entries => entries;

    public bool IsToday => isToday;

    /// <summary>The end of a way to a target that lasts until the arrival.</summary>
    /// <param name="walker">The units as they walk.</param>
    /// <param name="isTaken">Whether the units go into the place, also with a fight.</param>
    public static SeatWayEnd At(SeatScout scout, SeatLand land, SeatTarget target, IReadOnlyList<SeatUnit> units, SeatWalker walker, bool isTaken)
    {
        if (!isTaken || scout.FindSite(target.Site) is not { } site || !SeatLand.IsClosed(site, seat: scout.Seat.Index))
        {
            return new SeatWayEnd(field => target.IsReached(scout, land: land, field: field, units: units), entries: []);
        }

        MapCoordinate[] entries = [.. site.Fields.Where(entry => land.IsOnMap(entry) && land.EntryCost(walker, field: entry) != MovePoints.Impassable)];
        return new SeatWayEnd(field => target.IsReached(scout, land: land, field: field, units: units) && Array.Exists(entries, entry => SeatScout.Distance(entry, second: field) == 1), entries: entries);
    }

    /// <summary>The end of a way from where the units attack or talk on this day.</summary>
    public static SeatWayEnd Beside(SeatLand land, MapCoordinate source, MapCoordinate target)
        => new(field => SeatScout.Distance(field, second: target) == 1 && (field == source || land.IsFree(field)), entries: [target], isToday: true);
}

/// <summary>The way of a group.</summary>
/// <param name="Route">The fields of it, with the one that the units attack or talk to at its end.</param>
/// <param name="UnsafeNight">The first night that the units can spend on ice that melts under them, or null.</param>
internal sealed record SeatWay(SeatRoute Route, (MapCoordinate Place, int NightCount)? UnsafeNight)
{
    public bool NeedsRisk => UnsafeNight is not null;

    /// <summary>Whether the units stand where the way ends.</summary>
    public bool IsOver => Route.Steps.All(static step => step.IsContested);

    /// <summary>The days of the way, with the nights on ice that it cannot avoid.</summary>
    public (int TodayCount, int NightCount)? Plan(SeatWalker walker) => Route.Plan(NeedsRisk ? walker.TakingIceRisk() : walker);

    /// <summary>Whether the night is the one before a fight or a talk that has no good end.</summary>
    public bool IsBesideTarget => UnsafeNight is { Place: var place } && Route.Steps is [.., { IsContested: true }] && place == (Route.Steps is [.., var before, _] ? before.Place : Route.Source);

    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatWay does not support identity hashing on the game thread (issue 417).");
}

/// <param name="IsSafeNight">Whether the ground of a field is there through the night that is so many days from now.</param>
internal sealed record SeatRoute(MapCoordinate Source, IReadOnlyList<SeatRouteStep> Steps, Func<MapCoordinate, int, bool> IsSafeNight)
{
    public int Cost => Steps.Sum(static step => step.Cost);

    public MapCoordinate Target => Steps is [.., var last] ? last.Place : Source;

    /// <summary>
    /// Splits the route into days. Movement that is left at the end of a day is lost, and a day ends only on a field
    /// where no own army stands. Ice that can melt under the walker in that night is no such field, so the walker waits
    /// before it and crosses it in one day.
    /// </summary>
    /// <returns>The count of the steps of today and the count of the nights before the arrival, or null when a day has no room to stop.</returns>
    public (int TodayCount, int NightCount)? Plan(SeatWalker walker) => Nights(walker, isSafeOnIce: walker.IsSafeOnIce) is { } nights ? (nights[0].StepCount, nights.Count - 1) : null;

    /// <summary>The first night on ice that can melt under the walker, when no plan does without one, or null.</summary>
    public (MapCoordinate Place, int NightCount)? FindUnsafeNight(SeatWalker walker)
    {
        if (walker.IsSafeOnIce || Nights(walker, isSafeOnIce: false) is not null || Nights(walker, isSafeOnIce: true) is not { } nights)
        {
            return null;
        }

        (int stepCount, int nightCount) = nights.First(night => PlacesAfter(night.StepCount).Any(place => !IsSafeNight(place, night.NightCount)));
        return (PlacesAfter(stepCount).First(place => !IsSafeNight(place, nightCount)), nightCount);
    }

    // The fields where the units can stand after so many steps. Before a fight or a talk nobody knows whether they get in.
    private MapCoordinate[] PlacesAfter(int stepCount) => stepCount != 0 && Steps[stepCount - 1].IsContested ? [PlaceAfter(stepCount - 1), PlaceAfter(stepCount)] : [PlaceAfter(stepCount)];

    private MapCoordinate PlaceAfter(int stepCount) => stepCount == 0 ? Source : Steps[stepCount - 1].Place;

    // For each day how many steps of the route are done at its end, or null when a day has no room to stop.
    private List<(int StepCount, int NightCount)>? Nights(SeatWalker walker, bool isSafeOnIce)
    {
        int position = DayCount(0, points: walker.PointsToday, nightCount: 0);
        if (position == 0 && !CanStop(0))
        {
            return null;
        }

        List<(int StepCount, int NightCount)> nights = [(position, 0)];
        while (position < Steps.Count)
        {
            int count = DayCount(position, points: walker.PointsEachDay, nightCount: nights.Count);
            if (count == 0)
            {
                return null;
            }

            position += count;
            nights.Add((position, nights.Count));
        }

        return nights;

        bool CanStop(int stepCount, int nightCount = 0) => isSafeOnIce || Array.TrueForAll(PlacesAfter(stepCount), place => IsSafeNight(place, nightCount));

        int DayCount(int first, int points, int nightCount)
        {
            int result = 0;
            for (int i = first; i < Steps.Count && points >= Steps[i].Cost; i++)
            {
                points -= Steps[i].Cost;
                if ((!Steps[i].IsOccupied || i == Steps.Count - 1) && CanStop(i + 1, nightCount: nightCount))
                {
                    result = i - first + 1;
                }
            }

            return result;
        }
    }

    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatRoute does not support identity hashing on the game thread (issue 417).");
}
