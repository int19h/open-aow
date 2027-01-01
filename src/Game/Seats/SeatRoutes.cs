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
    private readonly Standing[] _standings;
    private readonly ILookup<int, FieldLink> _links;
    private readonly int _width;
    private readonly int _height;
    private readonly int _levelSize;

    // The state of the running search. A field counts as reached only when its mark is the number of the search.
    private readonly int[] _marks;
    private readonly int[] _costs;
    private readonly int[] _origins;
    private readonly List<int>[] _ring = [.. Enumerable.Range(0, count: RingSize).Select(static _ => new List<int>())];
    private int _mark;
    private bool[]? _edges;

    public SeatLand(SeatScout scout)
    {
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
        _mark++;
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
                int field = fields[i];
                openCount--;
                if (_costs[field] != cost)
                {
                    continue;
                }

                MapCoordinate place = PlaceOf(field);
                if (!visit(place, cost))
                {
                    return;
                }

                _costs[field] = ~cost;
                OpenNeighbors(field, place: place, cost: cost);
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

        void OpenNeighbors(int field, MapCoordinate place, int cost)
        {
            ReadOnlySpan<XYTableEntry> steps = HexGeometry.HexNumberToXYTable[place.X & 1].AsSpan()[1..(HexGeometry.NeighborCount + 1)];
            foreach (XYTableEntry step in steps)
            {
                int x = place.X + step.X, y = place.Y + step.Y;
                if (x >= 0 && y >= 0 && x < _width && y < _height)
                {
                    Enter((place.MapLevel * _levelSize) + (y * _width) + x, isFree: false);
                }
            }

            foreach (FieldLink link in _links[field])
            {
                Enter(IndexOf(link.Target), isFree: link.IsFree);
            }

            void Enter(int target, bool isFree)
            {
                SeatGround ground = _ground[target];
                int step = walker.CostOf(ground);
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

                Open(target, origin: field, cost: cost + (isFree ? 0 : step));
            }
        }
    }

    /// <summary>The way to the last field that <see cref="Search"/> gave to its visitor.</summary>
    public SeatRoute RouteTo(MapCoordinate target)
    {
        List<SeatRouteStep> steps = [];
        int field = IndexOf(target);
        while (_origins[field] != field)
        {
            int origin = _origins[field];
            steps.Add(new SeatRouteStep(PlaceOf(field), Cost: CostOf(field) - CostOf(origin), IsOccupied: _standings[field] != Standing.Free));
            field = origin;
        }

        steps.Reverse();
        return new SeatRoute(PlaceOf(field), Steps: steps);

        int CostOf(int index) => _costs[index] < 0 ? ~_costs[index] : _costs[index];
    }

    /// <summary>The cheapest way to the first field that fits, or null.</summary>
    public SeatRoute? FindRoute(MapCoordinate source, SeatWalker walker, Predicate<MapCoordinate> isGoal)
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

    private int IndexOf(MapCoordinate field) => (field.MapLevel * _levelSize) + (field.Y * _width) + field.X;

    private MapCoordinate PlaceOf(int field) => new(field % _levelSize % _width, Y: field % _levelSize / _width, MapLevel: field / _levelSize);
}

/// <summary>How a group moves: the movement for today and for a day, and what each ground costs.</summary>
internal sealed class SeatWalker
{
    private readonly MovePointTable _table;
    private readonly FieldHazards _harm;

    private SeatWalker(in MovePointTable table, IReadOnlyCollection<Troop> harmedUnits)
    {
        _table = table;
        _harm = Enum.GetValues<FieldHazards>().Where(hazard => harmedUnits.Any(troop => SeatGround.Harms(hazard, troop: troop))).Aggregate(FieldHazards.None, func: static (harm, hazard) => harm | hazard);
    }

    public int PointsToday { get; private init; }

    public int PointsEachDay { get; private init; }

    public bool IsTransport { get; private init; }

    /// <summary>Units of an own army.</summary>
    public static SeatWalker Of(Army army, TroopSelection units)
    {
        MovePointTable table = army.CreateMovePointTable(units);
        return new SeatWalker(in table, harmedUnits: [.. units])
        {
            PointsToday = army.MovePoints(units),
            PointsEachDay = army.Moves(units),
            IsTransport = army.Transporter(units) is not null,
        };
    }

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
internal readonly record struct SeatRouteStep(MapCoordinate Place, int Cost, bool IsOccupied);

internal sealed record SeatRoute(MapCoordinate Source, IReadOnlyList<SeatRouteStep> Steps)
{
    public int Cost => Steps.Sum(static step => step.Cost);

    public MapCoordinate Target => Steps is [.., var last] ? last.Place : Source;

    /// <summary>
    /// Splits the route into days. Movement that is left at the end of a day is lost, and a day ends only on a field
    /// where no own army stands.
    /// </summary>
    /// <returns>The count of the steps of today and the count of the nights before the arrival, or null when a day has no room to stop.</returns>
    public (int TodayCount, int NightCount)? Plan(SeatWalker walker)
    {
        int todayCount = DayCount(0, points: walker.PointsToday);
        int nightCount = 0;
        for (int position = todayCount; position < Steps.Count; nightCount++)
        {
            int count = DayCount(position, points: walker.PointsEachDay);
            if (count == 0)
            {
                return null;
            }

            position += count;
        }

        return (todayCount, nightCount);
    }

    private int DayCount(int first, int points)
    {
        int result = 0;
        for (int i = first; i < Steps.Count && points >= Steps[i].Cost; i++)
        {
            points -= Steps[i].Cost;
            if (!Steps[i].IsOccupied || i == Steps.Count - 1)
            {
                result = i - first + 1;
            }
        }

        return result;
    }

    // The synthesized hash takes the identity hash of the record's EqualityContract type, and game code takes no identity hash (issue 417).
    public override int GetHashCode()
        => throw new NotSupportedException("SeatRoute does not support identity hashing on the game thread (issue 417).");
}
