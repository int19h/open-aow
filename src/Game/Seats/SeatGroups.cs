using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;

namespace Aow.Game.Seats;

/// <summary>
/// The part of a view about the armies of the seat: the steps, the places to go to, the attacks and what can reach
/// them tonight.
/// </summary>
internal sealed class SeatGroups(SeatScout scout)
{
    /// <summary>A way that takes more days is not worth an offer.</summary>
    private const int LongestWay = 8;

    /// <summary>One edge of the unknown land inside this many days comes into the list, whatever else is near.</summary>
    private const int LongestWayToEdge = 3;

    private const int TownCount = 2, HoldingCount = 2, RuinCount = 1, OwnTownCount = 1, EdgeCount = 2, AttackCount = 3;

    /// <summary>A search past this day ends when it has enough places. The nearest ones are in the list then.</summary>
    private const int EnoughPlaces = 6, EnoughPlacesOfMany = 4;

    /// <summary>A seat with more armies than this gets fewer places for each, so the view keeps its size.</summary>
    private const int ManyArmies = 12;

    /// <summary>Two edges of the unknown land for one army are at least this far from each other.</summary>
    private const int EdgeDistance = 10;

    private const int UnseenRadius = 6;

    /// <summary>A hostile army counts as near for this many days after the sighting. Its range grows each day.</summary>
    private const int LongestMemory = 3;

    private const int LongestThreatList = 4;

    private readonly SeatScout _scout = scout;
    private readonly SeatLand _land = new(scout);
    private readonly List<string> _lines = [];
    private readonly List<SeatOffer> _offers = [];
    private readonly SortedSet<int> _namedContacts = [];
    private readonly SortedSet<int> _namedSites = [];
    private readonly Dictionary<MapCoordinate, List<SeatSite>> _siteGoals = [];
    private readonly Dictionary<MapCoordinate, List<SeatPrey>> _preyGoals = [];
    private readonly Dictionary<MapCoordinate, List<SeatContact>> _threats = [];

    public IReadOnlyList<string> Lines => _lines;

    public IReadOnlyList<SeatOffer> Offers => _offers;

    /// <summary>The foreign armies that the lines name. The view describes each of them.</summary>
    public IReadOnlySet<int> NamedContacts => _namedContacts;

    /// <summary>The sites that the lines name. The view describes each of them.</summary>
    public IReadOnlySet<int> NamedSites => _namedSites;

    /// <summary>Whether the site is worth a way: a town or a holding of nobody, of the independents or of an enemy, or a ruin that nobody searched.</summary>
    public static bool IsInteresting(SeatScout scout, SeatSite site) => site.Kind switch
    {
        SeatSiteKind.Town or SeatSiteKind.Holding => !site.IsRazed && (site.SeenDay is null || (site.Owner != scout.Seat.Index && (site.Owner is null || scout.IsHostile(site.Owner)))),
        SeatSiteKind.Ruin => !site.IsSearched,
        SeatSiteKind.Other or _ => false,
    };

    /// <summary>Reads the armies: the one of the leader first, the others in the order of the game.</summary>
    public void Read()
    {
        FindGoals();
        FindThreats();
        (Army Army, int Index)[] armies = [.. _scout.Player.Armies.Select(static (army, index) => (army, index))
            .Where(static pair => pair.army.FindArmyHexSprite() is not null)
            .OrderBy(pair => !pair.army.Units.Any(troop => troop == _scout.Player.Leader))
            .ThenBy(static pair => pair.index)];
        foreach ((Army army, int index) in armies)
        {
            AddArmy(army.FindArmyHexSprite()!, name: SeatView.Line($"A{index}"));
        }
    }

    // The fields where the way to a site ends, and the fields from where the seat attacks.
    private void FindGoals()
    {
        foreach (SeatSite site in _scout.Sites)
        {
            bool isOwnTown = site.Kind == SeatSiteKind.Town && site.Owner == _scout.Seat.Index;
            if (!isOwnTown && !IsInteresting(_scout, site: site))
            {
                continue;
            }

            bool isClosed = SeatLand.IsClosed(site, seat: _scout.Seat.Index);
            MapCoordinate[] beside = [.. site.Fields.Where(_land.IsOnMap).SelectMany(_land.NeighborsOf).Distinct().Where(field => !site.Fields.Contains(field))];
            foreach (MapCoordinate goal in isClosed || !_land.IsFree(site.Place) ? beside : [site.Place])
            {
                Add(_siteGoals, goal: goal, value: site);
            }

            if (isClosed && _scout.IsHostile(site.Owner) && _scout.SeesEmpty(site))
            {
                foreach (MapCoordinate field in site.Fields.Where(_land.IsOnMap))
                {
                    AddPrey(new SeatPrey(SiteName(site), Place: field, Contact: null, Site: site.Number, UnitCount: 0));
                }
            }
        }

        foreach (SeatContact contact in _scout.Contacts.Where(contact => contact.IsSeen && _scout.IsHostile(contact.Player)))
        {
            AddPrey(new SeatPrey(SeatView.Line($"E{contact.Number}"), Place: contact.Place, Contact: contact.Number, Site: null, UnitCount: contact.Units.Count));
        }

        void AddPrey(SeatPrey prey)
        {
            foreach (MapCoordinate goal in _land.NeighborsOf(prey.Place))
            {
                Add(_preyGoals, goal: goal, value: prey);
            }
        }
    }

    // Where each hostile army can be before the seat has its next turn. An army that the seat saw some days ago had more time.
    private void FindThreats()
    {
        foreach (SeatContact contact in _scout.Contacts.Where(contact => _scout.IsHostile(contact.Player) && _scout.Map.Day - contact.SeenDay <= LongestMemory))
        {
            SeatWalker walker = SeatWalker.Of(contact);
            int range = walker.PointsEachDay * (_scout.Map.Day - contact.SeenDay + 1);
            _land.Search(contact.Place, walker: walker, maximumCost: range, ignoresArmies: true, visit: (field, _) =>
            {
                Add(_threats, goal: field, value: contact);
                return true;
            });
        }
    }

    private static void Add<T>(Dictionary<MapCoordinate, List<T>> goals, MapCoordinate goal, T value)
    {
        if (!goals.TryGetValue(goal, out List<T>? values))
        {
            goals.Add(goal, value: values = []);
        }

        values.Add(value);
    }

    private void AddArmy(ArmyHexSprite sprite, string name)
    {
        Army army = sprite.Army;
        SeatUnit[] units = [.. army.Units.Select(static troop => new SeatUnit(troop.UnitId, Name: troop.GetName()))];
        string unitList = string.Join(", ", values: army.Units.Select((troop, index) =>
            SeatView.Line($"{index} {(troop == _scout.Player.Leader ? SeatText.LeaderMark : "")}{troop.GetName()}/{troop.GetHitPoints()}/{troop.MovePoints}")));
        string strength = SeatView.Line($"HP {army.Units.Sum(static troop => troop.GetHitPoints())} attack {army.Units.Sum(static troop => troop.GetAttack())} defense {army.Units.Sum(static troop => troop.GetDefense())}");
        _lines.Add($"{name} {SeatView.PlaceText(army.Location)} {unitList}. {strength}{DangerText(army.Location)}");
        AddJourney(army, name: name);
        AddSteps(sprite, name: name, units: units);
        AddPlaces(army, name: name, units: units);
    }

    private void AddJourney(Army army, string name)
    {
        foreach (SeatJourney journey in _scout.Journeys.Where(journey => journey.Place == army.Location))
        {
            if (journey.Target.Site is { } site)
            {
                _ = _namedSites.Add(site);
            }

            string travelers = string.Join(", ", values: journey.Units.Select(static unit => unit.Name));
            if (journey.StopReason is { } reason)
            {
                _lines.Add($"{travelers} stopped on the way to {journey.Target.Name}. {reason}");
                continue;
            }

            string handle = $"{name}.stop";
            _lines.Add(SeatView.Line($"{travelers} on the way to {journey.Target.Name}, planned arrival day {journey.ArrivalDay}. {handle} ends that"));
            _offers.Add(new SeatHaltOffer(handle, subject: name, target: journey.Target.Name, travelers: journey.Units));
            break;
        }
    }

    private void AddSteps(ArmyHexSprite sprite, string name, IReadOnlyList<SeatUnit> units)
    {
        List<string> steps = [];
        MapLevel level = _scout.Map.MapContainer[sprite.HexLevel];
        for (int number = 1; number <= HexGeometry.NeighborCount; number++)
        {
            (int x, int y) = HexGeometry.CenterHexNumberToHex(sprite.HexX, sprite.HexY, hexNumber: number);
            MapCoordinate target = new(x, Y: y, MapLevel: sprite.HexLevel);
            if (!_land.IsOnMap(target))
            {
                continue;
            }

            if (!_scout.IsSeen(target))
            {
                steps.Add(SeatView.Line($"{number} ?"));
                continue;
            }

            MapField field = level.GetField(x, y);
            string place = SeatView.Line($"{x},{y} {field.TryGetTerrain()}{(field.OverlayType.ToOriginal() == MovementTables.FirstOverlay ? "" : $"/{field.OverlayType}")}{StandingText(target)}");
            if (StepText(sprite.Army, field: field) is not { } step)
            {
                steps.Add(SeatView.Line($"{number} {place}"));
                continue;
            }

            string handle = SeatView.Line($"{name}.{number}");
            steps.Add($"{handle} {place} {step}");
            _offers.Add(new SeatStepOffer(handle, subject: name, source: sprite.Army.Location, target: target, units: units));
        }

        _lines.Add($"steps {string.Join("; ", values: steps)}");
    }

    // Names only what the seat detects. An army whose units are all concealed from the seat leaves no trace in the view.
    private string StandingText(MapCoordinate place)
    {
        string site = _scout.Sites.FirstOrDefault(site => site.Fields.Contains(place)) is { } known ? $" {SiteName(known)}" : "";
        if (_scout.Contacts.FirstOrDefault(contact => contact.IsSeen && contact.Place == place) is { } contact)
        {
            _ = _namedContacts.Add(contact.Number);
            return SeatView.Line($"{site} E{contact.Number}");
        }

        return SeatUnits.FindArmy(_scout.Map, location: place) is { Army: var army } && army.Player == _scout.Seat ? SeatView.Line($"{site} own {army.Units.Count} units") : site;
    }

    /// <summary>
    /// The cost of the step for the whole army and the units that can make it, or null when no unit can. It reads the
    /// terrain and what the cursor shows over the field, so a hidden army does not change it.
    /// </summary>
    private string? StepText(Army army, MapField field)
    {
        MoveAction action = field.GetMoveAction(_scout.Seat);
        if (action is MoveAction.Attack or MoveAction.Negotiate)
        {
            return null;
        }

        Army? joined = action == MoveAction.Combine ? field.FindArmyHexSprite()?.Army : null;
        int[] ableUnits = [.. Enumerable.Range(0, count: army.Units.Count).Where(index => CanStep(TroopSelection.Of(army.Units, selected: [army.Units[index]])))];
        TroopSelection all = TroopSelection.All(army);
        return CanStep(all)
            ? SeatView.Line($"{Cost(all)}")
            : ableUnits.Length == 0
            ? null
            : SeatView.Line($"{Cost(TroopSelection.Of(army.Units, selected: ableUnits.Select(index => army.Units[index])))} only units {string.Join(",", values: ableUnits)}");

        int Cost(TroopSelection units) => army.CreateMovePointTable(units).CostOf(field.TerrainNumber, overlayIndex: field.OverlayType.ToOriginal() - MovementTables.FirstOverlay);

        bool CanStep(TroopSelection units)
            => Cost(units) is var cost && cost != MovePoints.Impassable && cost <= army.MovePoints(units) && joined?.CanCombine(army, units: units) != false;
    }

    private void AddPlaces(Army army, string name, IReadOnlyList<SeatUnit> units)
    {
        SeatWalker walker = SeatWalker.Of(army, units: TroopSelection.All(army));
        if (walker.PointsEachDay <= 0)
        {
            return;
        }

        int enoughPlaces = _scout.Player.Armies.Count > ManyArmies ? EnoughPlacesOfMany : EnoughPlaces;
        MapCoordinate source = army.Location;
        List<(SeatSite Site, MapCoordinate Field)> sites = [];
        List<MapCoordinate> edges = [];
        List<(SeatPrey Prey, int Cost)> preys = [];
        _land.Search(source, walker: walker, maximumCost: walker.PointsEachDay * LongestWay, ignoresArmies: false, visit: (field, cost) =>
        {
            if (field != source && !_land.IsFree(field))
            {
                return true;
            }

            foreach (SeatSite site in _siteGoals.GetValueOrDefault(field) ?? [])
            {
                if (!site.Fields.Contains(source) && !sites.Exists(found => found.Site == site) && sites.Count(found => IsSameKind(found.Site, second: site)) < CountOf(site))
                {
                    sites.Add((site, field));
                }
            }

            foreach (SeatPrey prey in _preyGoals.GetValueOrDefault(field) ?? [])
            {
                int entryCost = _land.EntryCost(walker, field: prey.Place);
                if (preys.Count < AttackCount && entryCost != MovePoints.Impassable && cost + entryCost <= walker.PointsToday && !preys.Exists(found => found.Prey.Name == prey.Name))
                {
                    preys.Add((prey, cost + entryCost));
                }
            }

            if (edges.Count < EdgeCount && _land.IsEdgeOfKnownLand(field) && edges.TrueForAll(edge => SeatScout.Distance(edge, second: field) >= EdgeDistance))
            {
                edges.Add(field);
            }

            return cost <= walker.PointsToday || sites.Count + edges.Count < enoughPlaces || (edges.Count == 0 && cost <= walker.PointsEachDay * LongestWayToEdge);
        });

        foreach ((SeatPrey prey, int cost) in preys)
        {
            _ = prey.Contact is { } contact ? _namedContacts.Add(contact) : _namedSites.Add(prey.Site!.Value);
            string handle = SeatView.Line($"{name}.attack.{(prey.Contact is null ? SeatView.Line($"P{prey.Site}") : prey.Name)}");
            _lines.Add(SeatView.Line($"{handle} today, cost {cost}{(prey.UnitCount == 0 ? ", no army seen inside" : "")}"));
            _offers.Add(new SeatAttackOffer(handle, subject: name, source: source, prey: prey, units: units));
        }

        foreach ((SeatSite site, MapCoordinate field) in sites)
        {
            _ = _namedSites.Add(site.Number);
            SeatTarget target = new(SiteName(site), Place: site.Place, Site: site.Number, IsOwnerKnown: site.SeenDay is not null, Owner: site.Owner);
            string note = site.Owner == _scout.Seat.Index ? " yours" : SeatLand.IsClosed(site, seat: _scout.Seat.Index) ? " beside it" : "";
            AddGo(SeatView.Line($"{name}.go.P{site.Number}"), target: target, field: field, note: note);
        }

        for (int i = 0; i < edges.Count; i++)
        {
            string edge = SeatView.PlaceText(edges[i]);
            AddGo(SeatView.Line($"{name}.go.U{i + 1}"), target: new SeatTarget($"the unknown land at {edge}", Place: edges[i]), field: edges[i], note: $" {edge}");
        }

        void AddGo(string handle, SeatTarget target, MapCoordinate field, string note)
        {
            SeatRoute route = _land.RouteTo(field);
            if (route.Steps.Count == 0 || route.Plan(walker) is not { } plan)
            {
                return;
            }

            MapCoordinate tonight = plan.TodayCount == 0 ? source : route.Steps[plan.TodayCount - 1].Place;
            string arrival = plan.NightCount == 0 ? "today" : SeatView.Line($"day {_scout.Map.Day + plan.NightCount}, tonight {SeatView.PlaceText(tonight)}");
            _lines.Add($"{handle}{note} {arrival}{DangerText(tonight)}");
            _offers.Add(new SeatGoOffer(handle, subject: name, source: source, target: target, units: units));
        }
    }

    private static string SiteName(SeatSite site) => SeatView.Line($"P{site.Number} {site.Name}");

    private bool IsSameKind(SeatSite first, SeatSite second) => first.Kind == second.Kind && first.Owner == _scout.Seat.Index == (second.Owner == _scout.Seat.Index);

    private int CountOf(SeatSite site) => site.Kind switch
    {
        SeatSiteKind.Town => site.Owner == _scout.Seat.Index ? OwnTownCount : TownCount,
        SeatSiteKind.Holding => HoldingCount,
        SeatSiteKind.Ruin => RuinCount,
        SeatSiteKind.Other or _ => 0,
    };

    private string DangerText(MapCoordinate place)
    {
        IReadOnlyList<SeatContact> threats = _threats.GetValueOrDefault(place) ?? [];
        List<string> names = [];
        foreach (SeatContact contact in threats.Take(LongestThreatList))
        {
            _ = _namedContacts.Add(contact.Number);
            names.Add(contact.IsSeen ? SeatView.Line($"E{contact.Number}") : SeatView.Line($"E{contact.Number}(d{contact.SeenDay})"));
        }

        if (threats.Count > LongestThreatList)
        {
            names.Add(SeatView.Line($"+{threats.Count - LongestThreatList}"));
        }

        int unseenCount = CountUnseen(place);
        return $"{(names.Count == 0 ? "" : $", reach {string.Join(' ', values: names)}")}{(unseenCount == 0 ? "" : SeatView.Line($", unseen {unseenCount}"))}";
    }

    private int CountUnseen(MapCoordinate place)
    {
        int result = 0;
        HexNumberWalkData walk = new(place.X, place.Y, radius: 0);
        while (walk.Radius <= UnseenRadius)
        {
            MapCoordinate field = new(walk.X, Y: walk.Y, MapLevel: place.MapLevel);
            result += _land.IsOnMap(field) && !_scout.IsSeen(field) ? 1 : 0;
            walk.Advance();
        }

        return result;
    }
}
