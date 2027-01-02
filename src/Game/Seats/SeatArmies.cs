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
/// <param name="HasFactsOfPlayers">Whether the line of another player has more than the relation and the plain offers.</param>
/// <param name="HasFactsOfPlaces">Whether the line of a place says when the seat saw it and who is inside.</param>
/// <param name="HasRareWorks">Whether the towns offer the works that they seldom need.</param>
/// <param name="SharesBuildLists">Whether a town that builds the same units as an earlier one names that one instead of the units.</param>
internal readonly record struct SeatArmyDetail(bool ShortensBusyArmies, int LongestWayList, bool HasSteps, bool HasFactsOfPlayers, bool HasFactsOfPlaces, bool HasRareWorks, bool SharesBuildLists);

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
    private readonly List<string> _idleArmies = [];
    private (SeatJourney Journey, Army? Army)[] _journeys = [];
    private readonly bool _hasMagicIce = HasMagicIce(scout);
    private SeatLand? _otherLand;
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

    /// <summary>The item bags that the lines name. The view describes each of them.</summary>
    public IReadOnlySet<int> NamedBags => _namedBags;

    /// <summary>Whether the site is worth a way: a town or a holding of nobody, of the independents or of an enemy, or a ruin that nobody searched.</summary>
    public static bool IsInteresting(SeatScout scout, SeatSite site) => site.Kind switch
    {
        SeatSiteKind.Town or SeatSiteKind.Holding => !site.IsRazed && (site.SeenDay is null || (site.Owner != scout.Seat.Index && (site.Owner is null || scout.IsHostile(site.Owner)))),
        SeatSiteKind.Ruin => !site.IsSearched,
        SeatSiteKind.Other or _ => false,
    };

    private static bool HasMagicIce(SeatScout scout) => Enumerable.Range(0, count: scout.Map.MapContainer.LevelCount).Any(level => HasIce(scout.GroundOf(level)));

    private static bool HasIce(ReadOnlySpan<SeatGround> fields)
    {
        foreach (SeatGround ground in fields)
        {
            if (ground.IsMagicIce)
            {
                return true;
            }
        }

        return false;
    }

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
                _lines.Add($"{travelers} with the goal {goal}{(journey.StopReason is { } pause ? $"waits. {pause} END goes on with it, " : "goes on with each END, ")}{goalHandle} ends that");
                _offers.Add(new SeatHaltOffer(goalHandle, subject: name, target: journey.Target.Name, travelers: journey.Group.Units));
                continue;
            }

            if (journey.StopReason is { } reason)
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
        SeatJourney[] journeys = [.. JourneysOf(army)];
        string[] idle = [.. army.Units.Index().Where(entry => !Array.Exists(journeys, journey => (journey.Goal is not null || journey.StopReason is null) && journey.Group.Units.Any(unit => unit.Id == entry.Item.UnitId)))
            .Select(static entry => SeatView.Line($"{entry.Index}"))];
        return idle.Length == 0 ? "" : idle.Length == army.Units.Count ? ", no order" : $", units {string.Join(",", value: idle)} without an order stay here";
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

        bool hasBuilder = HasBuilder(army);
        int enoughPlaces = _scout.Player.Armies.Count > ManyArmies ? EnoughPlacesOfMany : EnoughPlaces;
        MapCoordinate source = army.Location;
        List<(SeatSite Site, MapCoordinate Field)> sites = [];
        List<MapCoordinate> edges = [];
        List<SeatBag> bags = [];
        SeatBag[] wantedBags = army.Units.OfType<Hero>().Any(static hero => SeatItems.CountFreePlaces(hero) != 0) ? [.. _scout.Bags.Where(bag => bag.Place != source)] : [];
        List<(SeatPrey Prey, MapCoordinate Field, int Cost)> preys = [];
        List<(SeatParley Parley, MapCoordinate Field, int Cost)> parleys = [];
        _land.Search(source, walker: walker, maximumCost: walker.PointsEachDay * LongestWay, ignoresArmies: false, visit: (field, cost) =>
        {
            if (field != source && !_land.IsFree(field))
            {
                return true;
            }

            foreach (SeatSite site in _siteGoals.GetValueOrDefault(field) ?? [])
            {
                if ((hasBuilder || !site.IsRazed) && !site.Fields.Contains(source) && !sites.Exists(found => found.Site == site) && sites.Count(found => IsSameKind(found.Site, second: site)) < CountOf(site))
                {
                    sites.Add((site, field));
                }
            }

            if (bags.Count < BagCount && Array.Find(wantedBags, bag => bag.Place == field) is { } wantedBag)
            {
                bags.Add(wantedBag);
            }

            foreach (SeatPrey prey in _preyGoals.GetValueOrDefault(field) ?? [])
            {
                int entryCost = _land.EntryCost(walker, field: prey.Place);
                if (preys.Count < AttackCount && entryCost != MovePoints.Impassable && cost + entryCost <= walker.PointsToday && !preys.Exists(found => found.Prey.Name == prey.Name))
                {
                    preys.Add((prey, field, cost + entryCost));
                }
            }

            foreach (SeatParley parley in _talkGoals.GetValueOrDefault(field) ?? [])
            {
                int entryCost = _land.EntryCost(walker, field: parley.Place);
                if (parleys.Count < TalkCount && entryCost != MovePoints.Impassable && cost + entryCost <= walker.PointsToday && !parleys.Exists(found => found.Parley.Name == parley.Name))
                {
                    parleys.Add((parley, field, cost + entryCost));
                }
            }

            if (edges.Count < EdgeCount && _land.IsEdgeOfKnownLand(field) && edges.TrueForAll(edge => SeatScout.Distance(edge, second: field) >= EdgeDistance))
            {
                edges.Add(field);
            }

            return cost <= walker.PointsToday || sites.Count(found => found.Site.Kind != SeatSiteKind.Holding || found.Site.Owner != _scout.Seat.Index) + edges.Count < enoughPlaces || (edges.Count == 0 && cost <= walker.PointsEachDay * LongestWayToEdge);
        });

        int takeCount = Math.Clamp(_detail.LongestWayList, min: 1, max: TakeCount), holdCount = Math.Min(takeCount, val2: HoldCount), wayCount = sites.Count + bags.Count + edges.Count;
        bool canExplore = edges.Count != 0;
        MapCoordinate nearestEdge = edges.FirstOrDefault();
        SeatSite[] here = [.. _scout.Sites.Where(site => site.Owner == _scout.Seat.Index && site.Fields.Contains(source) && !JourneysOf(army).Any(journey => journey.Goal?.Kind == SeatGoalKind.Hold && journey.Target.Site == site.Number && journey.Group.Units.Count == army.Units.Count))];
        SeatSite[] places = [.. here, .. sites.Select(static found => found.Site).Where(static site => site is { IsRazed: false, Kind: SeatSiteKind.Town or SeatSiteKind.Holding })];
        sites = [.. sites.Take(_detail.LongestWayList)];
        bags = [.. bags.Take(_detail.LongestWayList)];
        edges = [.. edges.Take(_detail.LongestWayList)];
        foreach ((SeatPrey prey, MapCoordinate field, int cost) in preys)
        {
            _ = prey.Contact is { } contact ? _namedContacts.Add(contact) : _namedSites.Add(prey.Site!.Value);
            string handle = SeatView.Line($"{name}.attack.{(prey.Contact is null ? SeatView.Line($"P{prey.Site}") : prey.Name)}");
            string carrier = CarrierText(army, fields: [.. _land.RouteTo(field).Steps.Select(static step => step.Place), prey.Place]);
            string? problem = ProblemBeside(prey.Place);
            handle = problem is null ? handle : $"{handle}{RiskEnd}";
            _lines.Add(SeatView.Line($"{handle} today, cost {cost}{PreyText(prey)}{IceText(prey.Place)}{FightText(field)}{_scout.GroundAt(prey.Place).HarmText(army.Units)}{carrier}{(problem is null ? "" : $". {problem}")}"));
            _offers.Add(new SeatAttackOffer(handle, subject: name, prey: prey, units: units, takesIceRisk: problem is not null));
        }

        foreach ((SeatParley parley, MapCoordinate field, int cost) in parleys)
        {
            _ = parley.Contact is { } contact ? _namedContacts.Add(contact) : _namedSites.Add(parley.Site!.Value);
            string handle = SeatView.Line($"{name}.talk.{(parley.Contact is null ? SeatView.Line($"P{parley.Site}") : parley.Name)}");
            string carrier = CarrierText(army, fields: [.. _land.RouteTo(field).Steps.Select(static step => step.Place), parley.Place]);
            string? problem = ProblemBeside(parley.Place);
            handle = problem is null ? handle : $"{handle}{RiskEnd}";
            _lines.Add(SeatView.Line($"{handle} today, cost {cost}, {parley.Gold} gold, {JoinText(parley)}{carrier}{(problem is null ? "" : $". {problem}")}"));
            _offers.Add(new SeatTalkOffer(handle, subject: name, parley: parley, units: units, takesIceRisk: problem is not null));
        }

        foreach ((SeatSite site, MapCoordinate field) in sites)
        {
            _ = _namedSites.Add(site.Number);
            SeatTarget target = new(SiteName(site), Place: site.Place, Site: site.Number, IsOwnerKnown: site.IsOwnerKnown, Owner: site.Owner);
            string note = site.IsRazed || site.Kind == SeatSiteKind.Ruin ? "" : site.Owner == _scout.Seat.Index ? " yours" : SeatLand.IsClosed(site, seat: _scout.Seat.Index) ? " beside it, take goes in" : "";
            string next = site.IsRazed ? ", then rebuild" : site.Kind == SeatSiteKind.Ruin ? ", then search" : "";
            AddGo(SeatView.Line($"{name}.go.P{site.Number}"), target: target, field: field, note: note, next: next);
        }

        foreach (SeatBag bag in bags)
        {
            _ = _namedBags.Add(bag.Number);
            AddGo(SeatView.Line($"{name}.go.I{bag.Number}"), target: new SeatTarget(SeatView.Line($"the items I{bag.Number}"), Place: bag.Place, Bag: bag.Number), field: bag.Place, next: ", then pick");
        }

        for (int i = 0; i < edges.Count; i++)
        {
            string edge = SeatView.PlaceText(edges[i]);
            AddGo(SeatView.Line($"{name}.go.U{i + 1}"), target: new SeatTarget($"the unknown land at {edge}", Place: edges[i]), field: edges[i], note: $" {edge}");
        }

        _leftOutWayCount += wayCount - sites.Count - bags.Count - edges.Count;
        List<string> goals = [];
        foreach (SeatSite site in places.Where(site => site.Owner != _scout.Seat.Index).Take(takeCount).Concat(places.Where(site => site.Owner == _scout.Seat.Index).Take(holdCount)))
        {
            _ = _namedSites.Add(site.Number);
            SeatTarget target = new(SiteName(site), Place: site.Place, Site: site.Number, IsOwnerKnown: site.IsOwnerKnown, Owner: site.Owner);
            AddGoal(site.Owner == _scout.Seat.Index ? SeatGoalKind.Hold : SeatGoalKind.Take, target: target, place: SeatView.Line($".P{site.Number}"));
        }

        if (canExplore)
        {
            AddGoal(SeatGoalKind.Explore, target: new SeatTarget("the unknown land", Place: nearestEdge), place: "");
        }

        if (goals.Count != 0)
        {
            _lines.Add($"goals to choose {string.Join(", ", values: goals)}");
        }

        // A battle that nobody wins leaves the units on the field beside the target.
        string FightText(MapCoordinate field) => !walker.IsSafeOnIce && _scout.GroundAt(field).IsMagicIce ? $", fights from {SeatText.MagicIceWord}{SeatIceRules.MeltText(_scout, place: field)}" : "";

        string? ProblemBeside(MapCoordinate target) => _hasMagicIce && !walker.IsSafeOnIce ? SeatIceRules.ApproachProblem(_scout, army: army, group: TroopSelection.All(army), target: target) : null;

        void AddGoal(SeatGoalKind kind, SeatTarget target, string place)
        {
            string handle = $"{name}.{SeatGoals.WordOf(kind)}{place}", problem = "";
            bool takesRisk = false;
            if (_hasMagicIce && !walker.IsSafeOnIce && kind != SeatGoalKind.Explore && SeatIceRules.ProblemOf(_scout, army: army, group: TroopSelection.All(army), units: units, target: target, entersTarget: kind == SeatGoalKind.Take) is { } reason)
            {
                (handle, problem, takesRisk) = ($"{handle}{RiskEnd}", $" ({reason})", true);
            }

            goals.Add($"{handle}{problem}");
            _offers.Add(new SeatGoalOffer(handle, subject: name, goal: kind, target: target, unitCount: SeatGoals.CountInside(_scout, target: target), units: units, takesIceRisk: takesRisk));
        }

        void AddGo(string handle, SeatTarget target, MapCoordinate field, string note = "", string next = "")
        {
            SeatRoute route = _land.RouteTo(field);
            string problem = "";
            bool takesRisk = false;
            SeatWalker goer = walker;
            if (route.FindUnsafeNight(walker) is not null)
            {
                // Another search needs land of its own, because this one holds the ways to the next targets.
                route = (_otherLand ??= new SeatLand(_scout)).FindRoute(source, walker: walker, isGoal: other => other == field) ?? route;
                if (SeatIceRules.ProblemOf(_scout, army: army, group: TroopSelection.All(army), route: route, walker: walker) is { } reason)
                {
                    (problem, takesRisk, goer) = ($". {reason}", true, walker.TakingIceRisk());
                }
            }

            if (route.Steps.Count == 0 || route.Plan(goer) is not { } plan)
            {
                return;
            }

            MapCoordinate tonight = plan.TodayCount == 0 ? source : route.Steps[plan.TodayCount - 1].Place;
            string arrival = plan.NightCount == 0 ? "today" : SeatView.Line($"day {_scout.Map.Day + plan.NightCount}, tonight {SeatView.PlaceText(tonight)}{IceText(tonight)}");
            string order = takesRisk ? $"{handle}{RiskEnd}" : handle;
            _lines.Add($"{order}{note} {arrival}{next}{CrossingText(army, route: route, walker: walker)}{CarrierText(army, fields: route.Steps.Select(static step => step.Place))}{_dangers.Text(tonight)}{problem}");
            _offers.Add(new SeatGoOffer(order, subject: name, target: target, units: units, takesIceRisk: takesRisk));
        }
    }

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
        return $"joins: {units}{(otherCount == 0 ? "" : SeatView.Line($", {otherCount} stay"))}";
    }

    // What a player sees at the target before the click.
    private string PreyText(SeatPrey prey)
    {
        SeatSite? site = _scout.Sites.FirstOrDefault(site => SeatLand.IsClosed(site, seat: _scout.Seat.Index) && site.Fields.Contains(prey.Place));
        int? owner = prey.Contact is { } number ? _scout.FindContact(number)?.Player : site?.Owner;
        string stranger = _scout.RelationTo(owner) == DiplomaticRelation.Unknown ? $", {string.Format(CultureInfo.InvariantCulture, format: SeatText.NoWarYet, arg0: _scout.NameOf(owner!.Value))}" : "";
        return $"{(site is { HasWalls: true } ? ", walls" : "")}{(prey.UnitCount == 0 ? ", no army seen inside" : "")}{stranger}";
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
