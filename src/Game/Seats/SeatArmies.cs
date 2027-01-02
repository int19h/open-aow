using System.Globalization;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;

namespace Aow.Game.Seats;

/// <summary>How much a view tells about the own armies.</summary>
/// <param name="ShortensBusyArmies">Whether the armies that work on an order and have no news share one line.</param>
/// <param name="LongestWayList">How many ways of each kind another army has in the view: to sites, to items and to unknown land. A goal at the nearest site stays.</param>
/// <param name="HasSteps">Whether another army has the six fields around it in the view.</param>
internal readonly record struct SeatArmyDetail(bool ShortensBusyArmies, int LongestWayList, bool HasSteps);

/// <summary>An own army that can be in an own town after so many days.</summary>
// Equals and GetHashCode throw so a hash of this value cannot take an identity hash on the game thread (issue 417).
internal readonly record struct SeatRelief(int Town, int DayCount, SeatGoOffer Offer)
{
    public bool Equals(SeatRelief other)
        => throw new NotSupportedException("SeatRelief does not support value equality or identity hashing (issue 417).");

    public override int GetHashCode()
        => throw new NotSupportedException("SeatRelief does not support identity hashing on the game thread (issue 417).");
}

/// <summary>
/// The part of a view about the armies of the seat: the search of a ruin, the steps, the places to go to, the attacks,
/// the talks and what can reach them tonight.
/// </summary>
internal sealed class SeatArmies(SeatScout scout, SeatLand land, SeatDangers dangers, SeatArmyDetail detail)
{
    /// <summary>The end of a handle whose order takes the risk that ice melts under the units.</summary>
    internal const string RiskEnd = ".risk";

    /// <summary>A way that takes more days is not worth an offer.</summary>
    private const int LongestWay = 8;

    /// <summary>One edge of the unknown land inside this many days comes into the list, whatever else is near.</summary>
    private const int LongestWayToEdge = 3;

    private const int TownCount = 2, HoldingCount = 2, RuinCount = 1, OwnPlaceCount = 1, BagCount = 1, EdgeCount = 2, AttackCount = 3, TalkCount = 2, TakeCount = 2, HoldCount = 2;

    /// <summary>A search past this day ends when it has enough places. The nearest ones are in the list then.</summary>
    private const int EnoughPlaces = 6, EnoughPlacesOfMany = 4;

    /// <summary>A seat with more armies than this gets fewer places for each, so the view keeps its size.</summary>
    private const int ManyArmies = 12;

    /// <summary>Two edges of the unknown land for one army are at least this far from each other.</summary>
    private const int EdgeDistance = 10;

    private readonly SeatScout _scout = scout;
    private readonly SeatLand _land = land;
    private readonly SeatDangers _dangers = dangers;
    private readonly SeatArmyDetail _detail = detail;
    private readonly List<string> _lines = [];
    private readonly List<SeatOffer> _offers = [];
    private readonly SortedSet<int> _namedContacts = [];
    private readonly SortedSet<int> _namedSites = [];
    private readonly Dictionary<MapCoordinate, List<SeatSite>> _siteGoals = [];
    private readonly Dictionary<MapCoordinate, List<SeatPrey>> _preyGoals = [];
    private readonly Dictionary<MapCoordinate, List<SeatParley>> _talkGoals = [];
    private readonly SortedSet<int> _namedBags = [];
    private readonly List<string> _idleArmies = [], _movableArmies = [];
    private readonly List<SeatRelief> _reliefs = [];
    private (SeatJourney Journey, Army? Army)[] _journeys = [];
    private int _leftOutWayCount;
    private int _leftOutStepCount;

    public IReadOnlyList<string> Lines => _lines;

    public IReadOnlyList<SeatOffer> Offers => _offers;

    /// <summary>The foreign armies that the lines name. The view describes each of them.</summary>
    public IReadOnlySet<int> NamedContacts => _namedContacts;

    /// <summary>The sites that the lines name. The view describes each of them.</summary>
    public IReadOnlySet<int> NamedSites => _namedSites;

    /// <summary>The armies with a unit that has no order.</summary>
    public IReadOnlyList<string> IdleArmies => _idleArmies;

    /// <summary>The ones of them with a unit that can still make a step today.</summary>
    public IReadOnlyList<string> MovableArmies => _movableArmies;

    /// <summary>The armies that can be in an own town in time that something can attack. A danger names the orders.</summary>
    public IReadOnlyList<SeatRelief> Reliefs => _reliefs;

    /// <summary>The item bags that the lines name. The view describes each of them.</summary>
    public IReadOnlySet<int> NamedBags => _namedBags;

    /// <summary>Whether the site is worth a way: a town or a holding of nobody, of the independents or of an enemy, or a ruin that nobody searched.</summary>
    public static bool IsInteresting(SeatScout scout, SeatSite site) => site.Kind switch
    {
        SeatSiteKind.Town or SeatSiteKind.Holding => !site.IsRazed && (site.SeenDay is null || (site.Owner != scout.Seat.Index && (site.Owner is null || scout.IsHostile(site.Owner)))),
        SeatSiteKind.Ruin => !site.IsSearched,
        SeatSiteKind.Other or _ => false,
    };

    /// <summary>Reads the armies: the one of the leader first, the others in the order of their names.</summary>
    public void Read()
    {
        FindGoals();
        _journeys = [.. _scout.Journeys.Select(journey => (journey, _scout.FindLargestPart(journey.Group)))];
        Army[] armies = [.. _scout.Player.Armies.Where(static army => army.FindArmyHexSprite() is not null)
            .OrderBy(army => !army.Units.Any(troop => troop == _scout.Player.Leader))
            .ThenBy(static army => SeatGroup.Of(army).Number)];
        Army[] busyArmies = [.. armies.Where(army => _detail.ShortensBusyArmies && IsBusyWithoutNews(army))];
        foreach (Army army in armies.Where(army => !busyArmies.Contains(army)))
        {
            AddArmy(army.FindArmyHexSprite()!, group: SeatGroup.Of(army));
        }

        AddBusyArmies(busyArmies);
        if (_leftOutWayCount != 0)
        {
            _lines.Add(SeatView.Line($"And {_leftOutWayCount} more ways of these armies without room in this view."));
        }

        if (_leftOutStepCount != 0)
        {
            _lines.Add(SeatView.Line($"And the steps of {_leftOutStepCount} armies without room in this view."));
        }
    }

    // Each unit works on an order, nothing stopped it, nobody who matters is near, and the army is as well as the seat
    // knows it. A way never enters a field that harms its units, so only the field where the army stands counts.
    private bool IsBusyWithoutNews(Army army)
    {
        SeatJourney[] journeys = [.. JourneysOf(army)];
        return army.Units.All(troop => Array.Exists(journeys, journey => journey.StopReason is null && journey.Group.Units.Any(unit => unit.Id == troop.UnitId)))
            && _dangers.ReachText(army.Location).Length == 0
            && _scout.GroundAt(army.Location).HarmText(army.Units).Length == 0
            && !_scout.IsHurt(army);
    }

    private IEnumerable<SeatJourney> JourneysOf(Army army) => _journeys.Where(entry => entry.Army == army).Select(static entry => entry.Journey);

    // One line for all of them. The end of its order brings the whole text of an army back.
    private void AddBusyArmies(IReadOnlyList<Army> armies)
    {
        if (armies.Count == 0)
        {
            return;
        }

        List<string> texts = [];
        foreach (Army army in armies)
        {
            foreach (SeatJourney journey in JourneysOf(army))
            {
                string handle = $"{journey.Group.Name}.stop";
                string work = journey.Goal is null ? SeatView.Line($"to {journey.Target.Name}, day {journey.ArrivalDay}") : SeatGoals.NameOf(journey);
                texts.Add($"{handle} {SeatView.PlaceText(army.Location)} {work}");
                _offers.Add(new SeatHaltOffer(handle, subject: SeatGroup.Of(army).Name, target: journey.Target.Name, travelers: journey.Group.Units));
            }
        }

        _lines.Add(SeatView.Line($"{armies.Count} more armies work on their orders without news. This view has no room for their other offers, and .stop ends the order, so the next view has them: {string.Join("; ", values: texts)}"));
    }

    // The fields where the way to a site ends, and the fields from where the seat attacks.
    private void FindGoals()
    {
        bool hasBuilder = _scout.Player.Armies.Any(HasBuilder);
        foreach (SeatSite site in _scout.Sites)
        {
            bool isOwnPlace = site.Kind is SeatSiteKind.Town or SeatSiteKind.Holding && site.Owner == _scout.Seat.Index;
            if (!isOwnPlace && !IsInteresting(_scout, site: site) && !(site.IsRazed && hasBuilder))
            {
                continue;
            }

            // The way ends in the place or beside it, and the units say which of the two.
            foreach (MapCoordinate goal in site.Fields.Where(_land.IsOnMap).SelectMany(_land.NeighborsOf).Append(site.Place).Distinct())
            {
                Add(_siteGoals, goal: goal, value: site);
            }

            if (SeatLand.IsClosed(site, seat: _scout.Seat.Index) && _scout.IsHostile(site.Owner) && _scout.SeesEmpty(site))
            {
                foreach (MapCoordinate field in site.Fields.Where(_land.IsOnMap))
                {
                    AddPrey(new SeatPrey(SiteName(site), Place: field, Contact: null, Site: site.Number, UnitCount: 0));
                }
            }

            if (_scout.FindTerms(site) is { } terms)
            {
                foreach (MapCoordinate field in site.Fields.Where(_land.IsOnMap))
                {
                    AddParley(new SeatParley(SiteName(site), Place: field, Contact: null, Site: site.Number, Gold: terms.Gold, Joiners: terms.Joiners));
                }
            }
        }

        foreach (SeatContact contact in _scout.Contacts.Where(contact => contact.IsSeen && _scout.IsHostile(contact.Player)))
        {
            AddPrey(new SeatPrey(SeatView.Line($"E{contact.Number}"), Place: contact.Place, Contact: contact.Number, Site: null, UnitCount: contact.Units.Count));
            if (_scout.FindTerms(contact) is { } terms)
            {
                AddParley(new SeatParley(SeatView.Line($"E{contact.Number}"), Place: contact.Place, Contact: contact.Number, Site: null, Gold: terms.Gold, Joiners: terms.Joiners));
            }
        }

        // A seat that cannot pay reads the price at the army or the town, and it has no offer.
        void AddParley(SeatParley parley)
        {
            foreach (MapCoordinate goal in parley.Gold <= _scout.Player.Gems ? _land.NeighborsOf(parley.Place) : [])
            {
                Add(_talkGoals, goal: goal, value: parley);
            }
        }

        void AddPrey(SeatPrey prey)
        {
            foreach (MapCoordinate goal in _land.NeighborsOf(prey.Place))
            {
                Add(_preyGoals, goal: goal, value: prey);
            }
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

    private void AddArmy(ArmyHexSprite sprite, SeatGroup group)
    {
        Army army = sprite.Army;
        string name = group.Name;
        IReadOnlyList<SeatUnit> units = group.Units;
        string unitList = string.Join(", ", values: army.Units.Select((troop, index) =>
            SeatView.Line($"{index} {(troop == _scout.Player.Leader ? SeatText.LeaderMark : "")}{troop.GetName()}/{troop.GetHitPoints()}/{troop.MovePoints}")));
        string strength = SeatView.Line($"HP {army.Units.Sum(static troop => troop.GetHitPoints())} attack {army.Units.Sum(static troop => troop.GetAttack())} defense {army.Units.Sum(static troop => troop.GetDefense())}");
        string idle = IdleText(army);
        if (idle.Length != 0)
        {
            _idleArmies.Add(name);
            if (CanMove(army))
            {
                _movableArmies.Add(name);
            }
        }

        string ice = SeatIceRules.StandText(_scout, army: army);
        _lines.Add($"{name} {SeatView.PlaceText(army.Location)}{ice}{(ice.Length == 0 ? "" : ".")} {unitList}. {strength}{_scout.GroundAt(army.Location).HarmText(army.Units)}{_dangers.Text(army.Location)}{FreePlacesText(army)}{MoraleText(army)}{idle}");
        AddJourneys(army, name: name);
        AddSearch(army, name: name, units: units);
        AddPickup(army, name: name, units: units);
        if (_detail.HasSteps)
        {
            AddSteps(sprite, name: name, units: units);
        }
        else
        {
            _leftOutStepCount++;
        }

        AddPlaces(army, name: name, units: units);
    }

    // Each journey has its own line and its own handle. Several of them can stand in one army, and the name of a group
    // is unique, because no unit has two journeys. A group that is not together anymore is at its largest part.
    private void AddJourneys(Army army, string name)
    {
        foreach (SeatJourney journey in JourneysOf(army))
        {
            if (journey.Target.Site is { } site)
            {
                _ = _namedSites.Add(site);
            }

            string travelers = string.Join(", ", values: journey.Group.Units.Select(static unit => unit.Name));
            if (journey.Goal is { Kind: var kind })
            {
                string goalHandle = $"{journey.Group.Name}.stop", goal = $"{SeatGoals.WordOf(kind)} {(kind == SeatGoalKind.Explore ? "" : $"{journey.Target.Name} ")}";
                _lines.Add($"{travelers} with the goal {goal}{(journey.StopText is { } pause ? $"waits. {pause} END goes on with it, " : "goes on with each END, ")}{goalHandle} ends that");
                _offers.Add(new SeatHaltOffer(goalHandle, subject: name, target: journey.Target.Name, travelers: journey.Group.Units));
                continue;
            }

            if (journey.StopText is { } reason)
            {
                _lines.Add($"{travelers} stopped on the way to {journey.Target.Name}. {reason} They wait for a new order");
                continue;
            }

            string handle = $"{journey.Group.Name}.stop";
            _lines.Add(SeatView.Line($"{travelers} on the way to {journey.Target.Name}, planned arrival day {journey.ArrivalDay}. {handle} ends that"));
            _offers.Add(new SeatHaltOffer(handle, subject: name, target: journey.Target.Name, travelers: journey.Group.Units));
        }
    }

    // The button of the game, with what the panel says: nobody knows the guards before the search.
    private void AddSearch(Army army, string name, IReadOnlyList<SeatUnit> units)
    {
        if (_scout.FindSite(army.Location) is not { Kind: SeatSiteKind.Ruin, IsSearched: false } site)
        {
            return;
        }

        _ = _namedSites.Add(site.Number);
        string handle = SeatView.Line($"{name}.search.P{site.Number}");
        _lines.Add($"{handle} {site.Name} now, {SeatText.SearchNote}");
        _offers.Add(new SeatSearchOffer(handle, subject: name, place: site.Place, placeName: SiteName(site), units: units));
    }

    // The button of the panel over an item bag. It needs a hero with a place for one of the items.
    private void AddPickup(Army army, string name, IReadOnlyList<SeatUnit> units)
    {
        if (_scout.FindBag(army.Location) is not { } bag || new SeatItems(_scout, place: bag.Place, units: units).IsOver)
        {
            return;
        }

        _ = _namedBags.Add(bag.Number);
        string handle = SeatView.Line($"{name}.pick.I{bag.Number}");
        _lines.Add($"{handle} now, {string.Join(", ", values: bag.Items!.Select(static item => item.Name))}");
        _offers.Add(new SeatPickOffer(handle, subject: name, place: bag.Place, units: units));
    }

    private static string MoraleText(Army army)
    {
        string units = string.Join(",", values: army.Units.Index().Where(static entry => Army.IsNearDesertion(entry.Item)).Select(static entry => SeatView.Line($"{entry.Index}")));
        return units.Length == 0 ? "" : $", units {units} near desertion by low morale";
    }

    // A player sees that an army stands still. A model that reads the same places each day takes them for the way of the army.
    private string IdleText(Army army)
    {
        string[] idle = [.. IdleUnits(army).Select(static index => SeatView.Line($"{index}"))];
        return idle.Length == 0 ? "" : idle.Length == army.Units.Count ? ", no order" : $", units {string.Join(",", value: idle)} without an order stay here";
    }

    private int[] IdleUnits(Army army)
    {
        SeatJourney[] journeys = [.. JourneysOf(army)];
        return [.. army.Units.Index().Where(entry => !Array.Exists(journeys, journey => (journey.Goal is not null || journey.StopReason is null) && journey.Group.Units.Any(unit => unit.Id == entry.Item.UnitId))).Select(static entry => entry.Index)];
    }

    // How many items each hero of the army has room for, besides the ones that the hero can wear.
    private static string FreePlacesText(Army army)
    {
        string places = string.Join(", ", values: army.Units.Select(static (troop, index) => (Hero: troop as Hero, Index: index)).Where(static unit => unit.Hero is not null)
            .Select(static unit => SeatView.Line($"unit {unit.Index} {SeatItems.CountFreePlaces(unit.Hero!)}")));
        return places.Length == 0 ? "" : $", free item places: {places}";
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
            steps.Add($"{handle} {place} {step}{IceText(target)}{_scout.GroundAt(target).HarmText(sprite.Army.Units)}{CarrierText(sprite.Army, fields: [target])}");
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
        int[] ableUnits = AbleUnits(army, field: field);
        TroopSelection all = TroopSelection.All(army);
        return ableUnits.Length == 0
            ? null
            : CanStep(army, units: all, field: field)
            ? SeatView.Line($"{StepCost(army, units: all, field: field)}")
            : SeatView.Line($"{StepCost(army, units: TroopSelection.Of(army.Units, selected: ableUnits.Select(index => army.Units[index])), field: field)} only units {string.Join(",", values: ableUnits)}");
    }

    private int[] AbleUnits(Army army, MapField field)
        => field.GetMoveAction(_scout.Seat) is MoveAction.Attack or MoveAction.Negotiate
            ? []
            : [.. Enumerable.Range(0, count: army.Units.Count).Where(index => CanStep(army, units: TroopSelection.Of(army.Units, selected: [army.Units[index]]), field: field))];

    private bool CanStep(Army army, TroopSelection units, MapField field)
        => StepCost(army, units: units, field: field) is var cost && cost != MovePoints.Impassable && cost <= army.MovePoints(units)
            && (field.GetMoveAction(_scout.Seat) == MoveAction.Combine ? field.FindArmyHexSprite()?.Army : null)?.CanCombine(army, units: units) != false;

    private static int StepCost(Army army, TroopSelection units, MapField field)
        => army.CreateMovePointTable(units).CostOf(field.TerrainNumber, overlayIndex: field.OverlayType.ToOriginal() - MovementTables.FirstOverlay);

    // A unit without an order can make one step onto a field that the seat sees.
    private bool CanMove(Army army)
    {
        int[] idle = IdleUnits(army);
        MapLevel level = _scout.Map.MapContainer[army.Location.MapLevel];
        return _land.NeighborsOf(army.Location).Where(_scout.IsSeen).Any(place => AbleUnits(army, field: level.GetField(place.X, place.Y)).Intersect(idle).Any());
    }

    private void AddReliefs(Army army, SeatWalker walker, string name, IReadOnlyList<SeatUnit> units)
    {
        foreach (int number in _dangers.PressedTowns)
        {
            SeatSite town = _scout.FindSite(number)!;
            if (town.Fields.Contains(army.Location) || SeatScout.Distance(army.Location, second: town.Place) > walker.PointsToday + (walker.PointsEachDay * SeatDangers.SumDays))
            {
                continue;
            }

            SeatTarget target = TargetOf(town);
            SeatWayEnd end = SeatWayEnd.At(_scout, land: _land, target: target, units: units, walker: walker, isTaken: false);
            if (_land.FindWay(army.Location, walker: walker, end: end) is { } way && way.Plan(walker) is { NightCount: <= SeatDangers.SumDays and var nightCount } && SeatIceRules.ProblemOf(_scout, army: army, group: TroopSelection.All(army), way: way) is null)
            {
                string handle = SeatView.Line($"{name}.go.P{number}");
                _reliefs.Add(new SeatRelief(number, DayCount: nightCount, Offer: new SeatGoOffer(handle, subject: name, target: target, units: units)));
            }
        }
    }

    private void AddPlaces(Army army, string name, IReadOnlyList<SeatUnit> units)
    {
        SeatWalker walker = _land.WalkerOf(army);
        if (walker.PointsEachDay <= 0)
        {
            return;
        }

        AddReliefs(army, walker: walker, name: name, units: units);
        bool hasBuilder = HasBuilder(army);
        int enoughPlaces = _scout.Player.Armies.Count > ManyArmies ? EnoughPlacesOfMany : EnoughPlaces;
        MapCoordinate source = army.Location;
        List<(SeatSite Site, SeatWayEnd End, SeatRoute Route)> sites = [];
        List<(MapCoordinate Field, SeatRoute Route)> edges = [];
        List<(SeatBag Bag, SeatRoute Route)> bags = [];
        Dictionary<int, SeatWayEnd> siteEnds = [];
        SeatBag[] wantedBags = army.Units.OfType<Hero>().Any(static hero => SeatItems.CountFreePlaces(hero) != 0) ? [.. _scout.Bags.Where(bag => bag.Place != source)] : [];
        List<(SeatPrey Prey, SeatRoute Route)> preys = [];
        List<(SeatParley Parley, SeatRoute Route)> parleys = [];
        _land.Search(source, walker: walker, maximumCost: walker.PointsEachDay * LongestWay, ignoresArmies: false, visit: (field, cost) =>
        {
            foreach (SeatSite site in _siteGoals.GetValueOrDefault(field) ?? [])
            {
                if ((hasBuilder || !site.IsRazed) && !site.Fields.Contains(source) && !sites.Exists(found => found.Site == site) && sites.Count(found => IsSameKind(found.Site, second: site)) < CountOf(site))
                {
                    if (!siteEnds.TryGetValue(site.Number, out SeatWayEnd? end))
                    {
                        siteEnds.Add(site.Number, value: end = EndAt(TargetOf(site), isTaken: false));
                    }

                    if (end.IsEnd(field))
                    {
                        sites.Add((site, end, _land.RouteTo(field)));
                    }
                }
            }

            if (field != source && !_land.IsFree(field))
            {
                return true;
            }

            if (bags.Count < BagCount && Array.Find(wantedBags, bag => bag.Place == field) is { } wantedBag)
            {
                bags.Add((wantedBag, _land.RouteTo(field)));
            }

            foreach (SeatPrey prey in _preyGoals.GetValueOrDefault(field) ?? [])
            {
                int entryCost = _land.EntryCost(walker, field: prey.Place);
                if (preys.Count < AttackCount && entryCost != MovePoints.Impassable && cost + entryCost <= walker.PointsToday && !preys.Exists(found => found.Prey.Name == prey.Name))
                {
                    preys.Add((prey, _land.RouteTo(field)));
                }
            }

            foreach (SeatParley parley in _talkGoals.GetValueOrDefault(field) ?? [])
            {
                int entryCost = _land.EntryCost(walker, field: parley.Place);
                if (parleys.Count < TalkCount && entryCost != MovePoints.Impassable && cost + entryCost <= walker.PointsToday && !parleys.Exists(found => found.Parley.Name == parley.Name))
                {
                    parleys.Add((parley, _land.RouteTo(field)));
                }
            }

            if (edges.Count < EdgeCount && _land.IsEdgeOfKnownLand(field) && edges.TrueForAll(edge => SeatScout.Distance(edge.Field, second: field) >= EdgeDistance))
            {
                edges.Add((field, _land.RouteTo(field)));
            }

            return cost <= walker.PointsToday || sites.Count(found => found.Site.Kind != SeatSiteKind.Holding || found.Site.Owner != _scout.Seat.Index) + edges.Count < enoughPlaces || (edges.Count == 0 && cost <= walker.PointsEachDay * LongestWayToEdge);
        });

        int takeCount = Math.Clamp(_detail.LongestWayList, min: 1, max: TakeCount), holdCount = Math.Min(takeCount, val2: HoldCount), wayCount = sites.Count + bags.Count + edges.Count;
        bool canExplore = edges.Count != 0;
        MapCoordinate nearestEdge = edges.FirstOrDefault().Field;
        SeatSite[] here = [.. _scout.Sites.Where(site => site.Owner == _scout.Seat.Index && site.Fields.Contains(source) && !JourneysOf(army).Any(journey => journey.Goal?.Kind == SeatGoalKind.Hold && journey.Target.Site == site.Number && journey.Group.Units.Count == army.Units.Count))];
        SeatSite[] places = [.. here, .. sites.Select(static found => found.Site).Where(static site => site is { IsRazed: false, Kind: SeatSiteKind.Town or SeatSiteKind.Holding })];
        sites = [.. sites.Take(_detail.LongestWayList)];
        bags = [.. bags.Take(_detail.LongestWayList)];
        edges = [.. edges.Take(_detail.LongestWayList)];
        foreach ((SeatPrey prey, SeatRoute cheapest) in preys)
        {
            _ = prey.Contact is { } contact ? _namedContacts.Add(contact) : _namedSites.Add(prey.Site!.Value);
            string handle = SeatView.Line($"{name}.attack.{(prey.Contact is null ? SeatView.Line($"P{prey.Site}") : prey.Name)}");
            (SeatRoute route, string? problem) = WayBeside(prey.Place, cheapest: cheapest);
            handle = problem is null ? handle : $"{handle}{RiskEnd}";
            _lines.Add(SeatView.Line($"{handle} today, cost {route.Cost}{PreyText(prey, army: army)}{IceText(prey.Place)}{_scout.GroundAt(prey.Place).HarmText(army.Units)}{CarrierText(army, fields: route.Steps.Select(static step => step.Place))}{(problem is null ? "" : $". {problem}")}"));
            _offers.Add(new SeatAttackOffer(handle, subject: name, prey: prey, units: units, takesIceRisk: problem is not null));
        }

        foreach ((SeatParley parley, SeatRoute cheapest) in parleys)
        {
            _ = parley.Contact is { } contact ? _namedContacts.Add(contact) : _namedSites.Add(parley.Site!.Value);
            string handle = SeatView.Line($"{name}.talk.{(parley.Contact is null ? SeatView.Line($"P{parley.Site}") : parley.Name)}");
            (SeatRoute route, string? problem) = WayBeside(parley.Place, cheapest: cheapest);
            handle = problem is null ? handle : $"{handle}{RiskEnd}";
            _lines.Add(SeatView.Line($"{handle} today, cost {route.Cost}, {parley.Gold} gold, {JoinText(parley)}{CarrierText(army, fields: route.Steps.Select(static step => step.Place))}{(problem is null ? "" : $". {problem}")}"));
            _offers.Add(new SeatTalkOffer(handle, subject: name, parley: parley, units: units, takesIceRisk: problem is not null));
        }

        foreach ((SeatSite site, SeatWayEnd end, SeatRoute cheapest) in sites)
        {
            _ = _namedSites.Add(site.Number);
            string note = site.IsRazed || site.Kind == SeatSiteKind.Ruin ? "" : site.Owner == _scout.Seat.Index ? " yours" : SeatLand.IsClosed(site, seat: _scout.Seat.Index) ? " beside it (take goes in)" : "";
            string next = site.IsRazed ? ", then rebuild" : site.Kind == SeatSiteKind.Ruin ? ", then search" : "";
            AddGo(SeatView.Line($"{name}.go.P{site.Number}"), target: TargetOf(site), end: end, cheapest: cheapest, note: note, next: next);
        }

        foreach ((SeatBag bag, SeatRoute cheapest) in bags)
        {
            _ = _namedBags.Add(bag.Number);
            SeatTarget target = new(SeatView.Line($"the items I{bag.Number}"), Place: bag.Place, Bag: bag.Number);
            AddGo(SeatView.Line($"{name}.go.I{bag.Number}"), target: target, end: EndAt(target, isTaken: false), cheapest: cheapest, next: ", then pick");
        }

        for (int i = 0; i < edges.Count; i++)
        {
            string edge = SeatView.PlaceText(edges[i].Field);
            SeatTarget target = new($"the unknown land at {edge}", Place: edges[i].Field);
            AddGo(SeatView.Line($"{name}.go.U{i + 1}"), target: target, end: EndAt(target, isTaken: false), cheapest: edges[i].Route, note: $" {edge}");
        }

        _leftOutWayCount += wayCount - sites.Count - bags.Count - edges.Count;
        List<string> goals = [];
        foreach (SeatSite site in places.Where(site => site.Owner != _scout.Seat.Index).Take(takeCount).Concat(places.Where(site => site.Owner == _scout.Seat.Index).Take(holdCount)))
        {
            _ = _namedSites.Add(site.Number);
            AddGoal(site.Owner == _scout.Seat.Index ? SeatGoalKind.Hold : SeatGoalKind.Take, target: TargetOf(site), place: SeatView.Line($".P{site.Number}"));
        }

        if (canExplore)
        {
            AddGoal(SeatGoalKind.Explore, target: new SeatTarget("the unknown land", Place: nearestEdge), place: "");
        }

        if (goals.Count != 0)
        {
            _lines.Add($"goals to choose {string.Join(", ", values: goals)}");
        }

        SeatWayEnd EndAt(SeatTarget target, bool isTaken) => SeatWayEnd.At(_scout, land: _land, target: target, units: units, walker: walker, isTaken: isTaken);

        // The way of an attack or a talk, and what can happen to the units in the night after it.
        (SeatRoute Route, string? Problem) WayBeside(MapCoordinate target, SeatRoute cheapest)
        {
            SeatWay way = _land.FindWay(source, walker: walker, end: SeatWayEnd.Beside(_land, source: source, target: target), cheapest: cheapest)!;
            return (way.Route, SeatIceRules.ProblemOf(_scout, army: army, group: TroopSelection.All(army), way: way));
        }

        void AddGoal(SeatGoalKind kind, SeatTarget target, string place)
        {
            // An assault that cannot even start ends the goal at once, so the offer says it.
            string handle = $"{name}.{SeatGoals.WordOf(kind)}{place}";
            string walls = kind == SeatGoalKind.Take && target.Site is { } site && _scout.FindSite(site) is { } closed && _scout.FindWallOutlook(closed, units: [.. army.Units]) is { HasBattle: false } ? _scout.WallText(closed, units: [.. army.Units]).TrimStart(',', ' ') : "";
            if (kind != SeatGoalKind.Explore)
            {
                // Units that get beside the place and not into it have no such goal.
                if (_land.FindWay(source, walker: walker, end: EndAt(target, isTaken: kind == SeatGoalKind.Take)) is not { } way)
                {
                    return;
                }

                foreach (SeatWay choice in way.Choices)
                {
                    string? reason = SeatIceRules.ProblemOf(_scout, army: army, group: TroopSelection.All(army), way: choice);
                    string soon = choice.NeedsRisk && way.Sooner is not null ? SeatView.Line($"there on day {_scout.Map.Day + choice.Plan(walker)!.Value.NightCount} and not on day {_scout.Map.Day + way.Plan(walker)!.Value.NightCount}. ") : "";
                    string problem = string.Join(". ", values: new[] { walls, reason is null ? "" : $"{soon}{reason}" }.Where(static text => text.Length != 0));
                    Add(reason is null ? handle : $"{handle}{RiskEnd}", problem: problem.Length == 0 ? "" : $" ({problem})", takesRisk: reason is not null);
                }
            }
            else
            {
                Add(handle, problem: "", takesRisk: false);
            }

            void Add(string order, string problem, bool takesRisk)
            {
                goals.Add($"{order}{problem}");
                _offers.Add(new SeatGoalOffer(order, subject: name, goal: kind, target: target, unitCount: SeatGoals.CountInside(_scout, target: target), units: units, takesIceRisk: takesRisk));
            }
        }

        void AddGo(string handle, SeatTarget target, SeatWayEnd end, SeatRoute cheapest, string note = "", string next = "")
        {
            foreach (SeatWay way in _land.FindWay(source, walker: walker, end: end, cheapest: cheapest)?.Choices ?? [])
            {
                AddWay(way);
            }

            void AddWay(SeatWay way)
            {
                if (way.IsOver || way.Plan(walker) is not { } plan)
                {
                    return;
                }

                SeatRoute route = way.Route;
                string problem = SeatIceRules.ProblemOf(_scout, army: army, group: TroopSelection.All(army), way: way) is { } reason ? $". {reason}" : "";

                MapCoordinate tonight = plan.TodayCount == 0 ? source : route.Steps[plan.TodayCount - 1].Place;
                string arrival = plan.NightCount == 0 ? "today" : SeatView.Line($"day {_scout.Map.Day + plan.NightCount}, tonight {SeatView.PlaceText(tonight)}{IceText(tonight)}");
                string order = way.NeedsRisk ? $"{handle}{RiskEnd}" : handle;
                _lines.Add($"{order}{note} {arrival}{next}{CrossingText(army, route: route, walker: walker)}{CarrierText(army, fields: route.Steps.Select(static step => step.Place))}{_dangers.Text(tonight)}{problem}");
                _offers.Add(new SeatGoOffer(order, subject: name, target: target, units: units, takesIceRisk: way.NeedsRisk));
            }
        }
    }

    private static SeatTarget TargetOf(SeatSite site) => new(SiteName(site), Place: site.Place, Site: site.Number, IsOwnerKnown: site.IsOwnerKnown, Owner: site.Owner);

    // The ice of a field where units stand or end their day.
    private string IceText(MapCoordinate place)
        => _scout.GroundAt(place) is not { IsIce: true } ground ? "" : $", {(ground.IsMagicIce ? $"{SeatText.MagicIce}{SeatIceRules.MeltText(_scout, place: place)}" : SeatText.NaturalIce)}";

    // The ice that a way crosses, with the field of it that melts first.
    private string CrossingText(Army army, SeatRoute route, SeatWalker walker)
    {
        if (walker.FreezesWater && route.Steps.Any(step => _land.EntryCost(walker, field: step.Place) == MovePoints.Impassable))
        {
            return $", over the ice that {SeatIceRules.FindFrostWalker(army, units: TroopSelection.All(army))!.GetName()} makes";
        }

        MapCoordinate[] frozen = [.. route.Steps.Select(static step => step.Place).Where(place => _scout.GroundAt(place).IsIce)];
        MapCoordinate[] magic = [.. frozen.Where(place => _scout.GroundAt(place).IsMagicIce).OrderBy(place => _scout.FindIceMeltDay(place) ?? 0)];
        return magic.Length != 0 ? $", over {SeatText.MagicIceWord}{SeatIceRules.MeltText(_scout, place: magic[0])}" : frozen.Length != 0 ? ", over natural ice" : "";
    }

    // Who joins, as the window marks it.
    private string JoinText(SeatParley parley)
    {
        string units = string.Join(", ", values: parley.Joiners.GroupBy(static unit => unit.Name).Select(static group => group.Count() == 1 ? group.Key : SeatView.Line($"{group.Count()} {group.Key}")));
        if (parley.Contact is not { } number)
        {
            return units.Length == 0 ? "the town joins" : $"the town joins with {units}";
        }

        int otherCount = _scout.FindContact(number)!.Units.Count - parley.Joiners.Count;
        return otherCount == 0 ? "all join" : SeatView.Line($"joins: {units}, {otherCount} stay");
    }

    // What a player sees at the target before the click.
    private string PreyText(SeatPrey prey, Army army)
    {
        SeatSite? site = _scout.Sites.FirstOrDefault(site => SeatLand.IsClosed(site, seat: _scout.Seat.Index) && site.Fields.Contains(prey.Place));
        int? owner = prey.Contact is { } number ? _scout.FindContact(number)?.Player : site?.Owner;
        string stranger = _scout.RelationTo(owner) == DiplomaticRelation.Unknown ? $", {string.Format(CultureInfo.InvariantCulture, format: SeatText.NoWarYet, arg0: _scout.NameOf(owner!.Value))}" : "";
        return $"{(site is { HasWalls: true } ? $", walls{_scout.WallText(site, units: [.. army.Units])}" : "")}{(prey.UnitCount == 0 ? ", no army seen inside" : "")}{stranger}";
    }

    // The unit that has to come along because it carries the others over some of the fields, or an empty text.
    private string CarrierText(Army army, IEnumerable<MapCoordinate> fields)
    {
        TroopSelection all = TroopSelection.All(army);
        if (army.Transporter(all) is not { } carrier || army.Units.Count == 1)
        {
            return "";
        }

        SeatWalker passengers = SeatWalker.Of(army, units: all.Except(carrier));
        return fields.Any(field => _land.EntryCost(passengers, field: field) == MovePoints.Impassable)
            ? SeatView.Line($", needs unit {army.Units.IndexOf(carrier)} along")
            : "";
    }

    private static string SiteName(SeatSite site) => SeatView.Line($"P{site.Number} {site.Name}");

    private bool IsSameKind(SeatSite first, SeatSite second) => first.Kind == second.Kind && first.IsRazed == second.IsRazed && first.Owner == _scout.Seat.Index == (second.Owner == _scout.Seat.Index);

    // A razed place is a target for an army that can build it again.
    private bool HasBuilder(Army army) => SeatRebuildOffer.FindBuilder(army, leader: _scout.Player.Leader) is not null;

    private int CountOf(SeatSite site) => site.Kind switch
    {
        SeatSiteKind.Town => site.Owner == _scout.Seat.Index ? OwnPlaceCount : TownCount,
        SeatSiteKind.Holding => site.Owner == _scout.Seat.Index ? OwnPlaceCount : HoldingCount,
        SeatSiteKind.Ruin => RuinCount,
        SeatSiteKind.Other or _ => 0,
    };
}
