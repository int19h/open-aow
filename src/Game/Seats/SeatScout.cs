using System.Globalization;
using System.Runtime.InteropServices;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World;
using Aow.Game.World.Hexes;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;

namespace Aow.Game.Seats;

/// <summary>
/// Watches the map for one seat and remembers what its screen shows (deviations.md section 363). The host asks for an
/// observation before each frame, also in the turns of the others, so the seat sees what a human player in front of
/// the screen sees and nothing more. Everything that a view, an offer or a route tells about the others comes from
/// here and never from the map itself.
/// </summary>
internal sealed class SeatScout
{
    /// <summary>A foreign army that comes this near stops a journey.</summary>
    private const int AlarmRadius = 8;

    /// <summary>A contact that left its field stays for this many days.</summary>
    private const int LeftContactDays = 3;

    /// <summary>
    /// An army that the seat last saw on open land stays for this many days. One in a town or a holding stays until
    /// the seat sees the place again, because guards do not walk away and each place has one of them at most.
    /// </summary>
    private const int OldSightingDays = 14;

    private readonly SeatGround[][] _ground;
    private readonly SortedDictionary<int, SeatSite> _sites = [];
    private readonly Dictionary<MapCoordinate, int> _siteNumbers = [];
    private readonly SortedDictionary<int, SeatContact> _contacts = [];
    private readonly Dictionary<MapCoordinate, IReadOnlyList<FieldLink>> _bridgeLinks = [];
    private readonly List<SeatJourney> _journeys = [];
    private int _nextSite = 1;
    private int _nextContact = 1;

    // The armies that the seat saw at the last observation. Between two observations a human player follows a moving
    // army with the eyes, so it keeps its number, and the player sees when it joins another one.
    private List<SeenArmy> _seenArmies = [];
    private int _battleCount;

    /// <summary>Starts to watch.</summary>
    /// <param name="previous">What the seat knew when the game was saved. Without it the seat starts with the explored map.</param>
    public SeatScout(StrategicMap map, PlayerId seat, SeatSightings? previous = null)
    {
        Map = map;
        Seat = seat;
        MapContainer container = map.MapContainer;
        _ground = [.. Enumerable.Range(0, count: container.LevelCount).Select(_ => new SeatGround[container.Width * container.Height])];
        _battleCount = CountBattles();
        if (previous is null)
        {
            return;
        }

        _nextSite = previous.NextSiteNumber;
        _nextContact = previous.NextContactNumber;
        ToldEvent = previous.ToldEvent;
        ToldArmies = previous.ToldArmies;
        OrderEvent = previous.OrderEvent;
        _journeys.AddRange(previous.Journeys);
        for (int level = 0; level < _ground.Length; level++)
        {
            SeatGround.FromText(previous.Ground[level]).CopyTo(_ground[level]);
        }

        foreach (SeatSite site in previous.Sites)
        {
            _sites.Add(site.Number, value: site);
            _siteNumbers.Add(site.Place, value: site.Number);
        }

        foreach (SeatContact contact in previous.Contacts)
        {
            _contacts.Add(contact.Number, value: contact);
        }

        foreach (SeatBridge bridge in previous.Bridges)
        {
            _bridgeLinks.Add(bridge.Place, value: bridge.Links);
        }
    }

    public StrategicMap Map { get; }

    public PlayerId Seat { get; }

    public Player Player => Map.Players[Seat];

    /// <summary>The sites in the order of their numbers.</summary>
    public IReadOnlyCollection<SeatSite> Sites => _sites.Values;

    /// <summary>The foreign armies in the order of their numbers.</summary>
    public IReadOnlyCollection<SeatContact> Contacts => _contacts.Values;

    public IReadOnlyList<SeatJourney> Journeys => _journeys;

    /// <summary>The passages that the seat can use: the ones where it knows the ground at both ends.</summary>
    public IEnumerable<FieldLink> Links => _bridgeLinks.Values.SelectMany(static links => links).Concat(_sites.Values.SelectMany(static site => site.Links))
        .Where(link => GroundAt(link.Source).IsKnown && GroundAt(link.Target).IsKnown);

    /// <summary>The newest event that a view told the seat, or null before the first view.</summary>
    public int? ToldEvent { get; private set; }

    /// <summary>The own armies under the names of the newest view.</summary>
    public IReadOnlyList<SeatToldArmy> ToldArmies { get; private set; } = [];

    /// <summary>The newest event when the newest order started.</summary>
    public int OrderEvent { get; private set; }

    /// <summary>The multi-step order that the game carries out now.</summary>
    public SeatErrand? Errand { get; set; }

    public SeatSightings Sightings => new()
    {
        Day = Map.Day,
        NextSiteNumber = _nextSite,
        NextContactNumber = _nextContact,
        ToldEvent = ToldEvent,
        ToldArmies = ToldArmies,
        OrderEvent = OrderEvent,
        Sites = [.. _sites.Values],
        Contacts = [.. _contacts.Values],
        Journeys = [.. _journeys],
        Bridges = [.. ByPlace(_bridgeLinks, placeOf: static links => links.Key).Select(static links => new SeatBridge(links.Key, Links: links.Value))],
        Ground = [.. _ground.Select(static level => SeatGround.ToText(level))],
    };

    // The order of two new numbers does not depend on the lists of the game.
    private static IEnumerable<T> ByPlace<T>(IEnumerable<T> items, Func<T, MapCoordinate> placeOf)
        => items.OrderBy(item => placeOf(item).MapLevel).ThenBy(item => placeOf(item).Y).ThenBy(item => placeOf(item).X);

    public SeatSite? FindSite(int? number) => number is { } known ? _sites.GetValueOrDefault(known) : null;

    public SeatSite? FindSite(MapCoordinate place) => FindSite(_siteNumbers.TryGetValue(place, out int number) ? number : null);

    /// <summary>The army in the site, seen now or remembered, or null when the seat knows of none.</summary>
    public SeatContact? FindGarrison(SeatSite site) => _contacts.Values.FirstOrDefault(contact => !contact.HasLeft && site.Fields.Contains(contact.Place));

    /// <summary>Whether the seat sees the field where a garrison stands, and nobody is there. A town can show its edge while its center is under fog.</summary>
    public bool SeesEmpty(SeatSite site) => site.IsSeen && IsSeen(site.Place) && FindGarrison(site) is null;

    public SeatContact? FindContact(int number) => _contacts.GetValueOrDefault(number);

    /// <summary>The ground of a level as the seat saw it last, row by row.</summary>
    public ReadOnlySpan<SeatGround> GroundOf(int level) => _ground[level];

    public SeatGround GroundAt(MapCoordinate place) => _ground[place.MapLevel][(place.Y * Map.MapContainer.Width) + place.X];

    /// <summary>Whether the seat attacks this player without breaking a treaty. The screen shows every relation.</summary>
    public bool IsHostile(int? player)
        => player == PlayerId.Independent.Index || RelationTo(player) is { AllowsAttack: true };

    /// <summary>The relation of the seat to another player, or null for the independents and for nobody.</summary>
    public DiplomaticRelation? RelationTo(int? player)
        => player is { } index && index != PlayerId.Independent.Index ? Map.Players.GetDiplomaticRelation(Seat, otherPlayer: PlayerId.FromInt32(index)) : null;

    public string NameOf(int player) => player == PlayerId.Independent.Index ? SeatText.Independents : Map.Players[PlayerId.FromInt32(player)].GetName();

    public bool IsSeen(MapCoordinate place) => IsSeen(Map.MapContainer.GetField(place.X, place.Y, place.MapLevel));

    public static int Distance(MapCoordinate first, MapCoordinate second)
        => first.MapLevel == second.MapLevel ? HexGeometry.DeltaHexToRadius(first.X, first.Y, second.X, second.Y) : int.MaxValue;

    public IReadOnlyList<SeatKnownArmy> KnownArmies() => [.. _contacts.Values.Select(static contact => new SeatKnownArmy(contact.Number, Place: contact.Place))];

    /// <summary>Keeps a journey in the place of the older one of these units.</summary>
    public void Keep(SeatJourney journey)
    {
        Drop(journey.Units);
        _journeys.Add(journey);
    }

    /// <summary>Forgets each journey that has one of the units.</summary>
    public void Drop(IReadOnlyCollection<SeatUnit> units) => _ = _journeys.RemoveAll(journey => journey.Units.Any(units.Contains));

    /// <summary>Forgets each journey whose units walk. Nothing is under way when no order runs.</summary>
    public void DropWalkers() => _ = _journeys.RemoveAll(static journey => journey.IsUnderWay);

    public SeatJourney? FindJourney(IReadOnlyCollection<SeatUnit> units) => _journeys.Find(journey => journey.Units.SequenceEqual(units));

    /// <summary>The id that names an own army: the one of its oldest unit. It stays while that unit lives, whatever else joins or leaves the army.</summary>
    public static int NumberOf(Army army) => army.Units.Min(static troop => troop.UnitId);

    /// <summary>How many of the units live.</summary>
    public int CountAlive(IReadOnlyCollection<SeatUnit> units) => Player.Armies.Sum(army => units.Count(unit => army.Units.FindId(unit.Id) is not null));

    /// <summary>
    /// Notes that the seat answered its view, so it knows the events, the stops and the names of that view. A view that
    /// nobody answered tells them again, also after a load.
    /// </summary>
    public void MarkTold()
    {
        ToldEvent = SeatNews.NewestEvent(Player) ?? ToldEvent ?? 0;
        ToldArmies = [.. Player.Armies.Select(static army => new SeatToldArmy(NumberOf(army), Units: [.. army.Units.Select(static troop => troop.UnitId)]))];
        foreach (ref SeatJourney journey in CollectionsMarshal.AsSpan(_journeys))
        {
            journey = journey.StopReason is null ? journey : journey with { IsStopShown = true };
        }
    }

    /// <summary>Notes that an order starts.</summary>
    public void MarkOrder() => OrderEvent = SeatNews.NewestEvent(Player) ?? 0;

    /// <summary>Looks at the map. It changes nothing in the game.</summary>
    public void Observe()
    {
        // In a hot seat game the screen shows the other player, and a battle hides the map.
        if (Map.SeatedPlayer != Seat || Map.CombatMap is not null)
        {
            return;
        }

        ObserveGround();
        ObserveSites();
        ObserveArmies();
        StopJourneys();
    }

    private void ObserveGround()
    {
        MapContainer container = Map.MapContainer;
        int exploredFlag = MapField.ExploredFlag(Seat);
        for (int level = 0; level < _ground.Length; level++)
        {
            SeatGround[] known = _ground[level];
            foreach (MapField field in container[level].Fields)
            {
                if (Map.ExplorationEnabled && (field.FieldFlags & exploredFlag) == 0)
                {
                    continue;
                }

                ref SeatGround ground = ref known[(field.HexY * container.Width) + field.HexX];
                if (ground.IsKnown && !IsSeen(field))
                {
                    continue;
                }

                SeatGround current = SeatGround.Of(field);
                if (current != ground)
                {
                    ground = current;
                    _ = _bridgeLinks.Remove(field.MapCoordinate);
                    if (field.OverlayType == OverlayType.Bridge && field.FindHexSprite(typeof(HexBridge)) is IFieldLink { Links: { Count: > 0 } links })
                    {
                        _bridgeLinks.Add(field.MapCoordinate, value: links);
                    }
                }
            }
        }
    }

    private void ObserveSites()
    {
        StructureControl structures = Map.StructureControl;
        List<Structure> newStructures = [];
        HashSet<MapCoordinate> places = [];
        for (int i = 0; i < structures.Count; i++)
        {
            Structure structure = structures[i]!;
            if (!structure.Status.Contains(MapObjectStatuses.PlacedOnMap))
            {
                continue;
            }

            MapCoordinate place = PlaceOf(structure);
            _ = places.Add(place);
            bool isSeen = !Map.FogEnabled || !structure.Fogged;
            if (FindSite(place) is { } known)
            {
                if (!isSeen && known.Owner == Seat.Index && OwnerOf(structure) != Seat.Index)
                {
                    // The list of its own towns tells a player that one is gone, and not who has it.
                    _sites[known.Number] = known with { IsSeen = false, Owner = null, LostDay = Map.Day };
                }
                else if (NeedsUpdate(known, structure: structure, isSeen: isSeen))
                {
                    _sites[known.Number] = isSeen ? SiteOf(structure, number: known.Number) : known with { IsSeen = false };
                }
            }
            else if (isSeen || !Map.ExplorationEnabled || structure.Owner.GetExplored(Seat))
            {
                newStructures.Add(structure);
            }
        }

        foreach (Structure structure in ByPlace(newStructures, placeOf: PlaceOf))
        {
            int number = _nextSite++;
            bool isSeen = !Map.FogEnabled || !structure.Fogged;
            _siteNumbers.Add(PlaceOf(structure), value: number);
            _sites.Add(number, value: isSeen ? SiteOf(structure, number: number) : MapOnlySiteOf(structure, number: number));
        }

        foreach (SeatSite site in _sites.Values.Where(site => !places.Contains(site.Place) && IsSeen(site.Place)).ToArray())
        {
            _ = _sites.Remove(site.Number);
            _ = _siteNumbers.Remove(site.Place);
        }
    }

    private bool NeedsUpdate(SeatSite known, Structure structure, bool isSeen)
        => isSeen
            ? !known.IsSeen || known.SeenDay != Map.Day || known.Owner != OwnerOf(structure) || known.IsRazed != structure.IsRazed || known.HasWalls != HasWalls(structure)
                || known.IsSearched != IsSearched(structure) || known.Name != structure.GetName() || known.WouldTalk != WouldTalk(structure) || !LinksOf(structure).SequenceEqual(known.Links)
            : known.IsSeen;

    /// <summary>The sites of the map at their places, as a base for <see cref="SeatPack"/>. Nothing of it comes into a view.</summary>
    public IReadOnlyDictionary<MapCoordinate, SeatSite> SitesOfMap()
    {
        Dictionary<MapCoordinate, SeatSite> sites = [];
        for (int i = 0; i < Map.StructureControl.Count; i++)
        {
            Structure structure = Map.StructureControl[i]!;
            _ = structure.Status.Contains(MapObjectStatuses.PlacedOnMap) && sites.TryAdd(PlaceOf(structure), value: SiteOf(structure, number: 0) with { SeenDay = null, IsSeen = false, WouldTalk = false });
        }

        return sites;
    }

    /// <summary>The same for the armies of the others, with all of their units.</summary>
    public IReadOnlyDictionary<MapCoordinate, SeatContact> ContactsOfMap()
    {
        Dictionary<MapCoordinate, SeatContact> contacts = [];
        foreach (Army army in ForeignArmies())
        {
            _ = contacts.TryAdd(army.Location, value: ContactOf(army, number: 0, detectedUnits: [.. Enumerable.Range(0, count: army.Units.Count)]) with { SeenDay = 0, IsSeen = false, WouldTalk = false });
        }

        return contacts;
    }

    /// <summary>The same for the ground of a level.</summary>
    public SeatGround[] GroundOfMap(int level)
    {
        SeatGround[] ground = new SeatGround[_ground[level].Length];
        foreach (MapField field in Map.MapContainer[level].Fields)
        {
            ground[(field.HexY * Map.MapContainer.Width) + field.HexX] = SeatGround.Of(field);
        }

        return ground;
    }

    private SeatSite SiteOf(Structure structure, int number) => new()
    {
        Number = number,
        Kind = KindOf(structure),
        Name = structure.GetName(),
        Place = PlaceOf(structure),
        Fields = FieldsOf(structure),
        SeenDay = Map.Day,
        IsSeen = true,
        Owner = OwnerOf(structure),
        IsGuarded = structure is PlayerStructure { IsRazed: false, Resource.Claimed: var isClaimed } && OwnerOf(structure) is { } owner && (isClaimed || owner != PlayerId.Independent.Index),
        IsRazed = structure.IsRazed,
        HasWalls = HasWalls(structure),
        IsSearched = IsSearched(structure),
        IsVictorySite = structure is PlayerStructure holding && holding.GetVictoryLocation(Seat),
        WouldTalk = WouldTalk(structure),
        Links = LinksOf(structure),
    };

    // The explored map shows that something stands there. Its name and its owner need a look at it.
    private SeatSite MapOnlySiteOf(Structure structure, int number) => new()
    {
        Number = number,
        Kind = KindOf(structure),
        Name = structure is City ? SeatText.UnknownTown : structure.EditName(),
        Place = PlaceOf(structure),
        Fields = FieldsOf(structure),
        IsGuarded = structure is PlayerStructure,
        Links = LinksOf(structure),
    };

    private static MapCoordinate PlaceOf(Structure structure) => new(structure.HexX, Y: structure.HexY, MapLevel: structure.HexLevel);

    private static SeatSiteKind KindOf(Structure structure) => structure switch
    {
        City => SeatSiteKind.Town,
        PlayerStructure => SeatSiteKind.Holding,
        ExplorationSite => SeatSiteKind.Ruin,
        _ => SeatSiteKind.Other,
    };

    private static int? OwnerOf(Structure structure) => (structure as PlayerStructure)?.Player.NormalizeOptional()?.Index;

    private static bool HasWalls(Structure structure)
        => structure is PlayerStructure && structure.Owner is var field && field.Ask<PlayerStructure, int>((holding, visit) => holding.GetWallType(field, visit: visit)) is not (null or 0);

    private static bool IsSearched(Structure structure) => structure is ExplorationSite { Explored: true };

    private static IReadOnlyList<MapCoordinate> FieldsOf(Structure structure)
        => [.. from index in Enumerable.Range(0, count: structure.Resource.TerrainList.Count)
               where structure.Resource.TerrainList.Terrain[index].Value is not null
               let field = HexGeometry.CenterHexNumberToHex(structure.HexX, structure.HexY, hexNumber: index)
               select new MapCoordinate(field.X, Y: field.Y, MapLevel: structure.HexLevel)];

    private static IReadOnlyList<FieldLink> LinksOf(Structure structure) => structure is IFieldLink { Links: var links } ? links : [];

    // The rule of the cursor over a town, asked only for the units that the seat detects, so a hidden one changes nothing.
    private bool WouldTalk(Structure structure)
    {
        if (structure is not City { IsRazed: false } city || city.Player != PlayerId.Independent || city.Mode.Contains(City.Modes.WarMode))
        {
            return false;
        }

        IReadOnlyList<MapCoordinate> fields = FieldsOf(city);
        Troop[] guards = [.. fields.Where(IsSeen).Select(field => SeatUnits.FindArmy(Map, location: field)?.Army).OfType<Army>()
            .SelectMany(army => DetectedUnits(army).Select(index => army.Units[index]))];
        return fields.All(IsSeen) && (guards.Length == 0 ? Map.Races.GetRace(city.Race).GetPlayerRelation(Seat).IsWellDisposed : Array.TrueForAll(guards, guard => guard.CanJoin(Seat)));
    }

    // The same for an army outside of a town or a holding. Inside, the cursor asks the place.
    private bool WouldTalk(Army army, int[] detectedUnits)
    {
        Troop[] units = [.. detectedUnits.Select(index => army.Units[index])];
        return army.Player == PlayerId.Independent && Array.Exists(units, unit => unit.OfferToJoin(Seat))
            && (!Array.Exists(units, static unit => unit.IsTransporter()) || Array.TrueForAll(units, unit => unit.CanJoin(Seat)))
            && !IsInside(army.Location);
    }

    private bool IsInside(MapCoordinate place) => _sites.Values.Any(site => site.IsGuarded && site.Fields.Contains(place));

    private void ObserveArmies()
    {
        int battleCount = CountBattles();
        bool hadBattle = battleCount > _battleCount;
        _battleCount = battleCount;
        List<SeenArmy> seenArmies = [];
        (Army Army, int[] DetectedUnits)[] detectedArmies = [.. ByPlace(DetectedArmies(), placeOf: static seen => seen.Army.Location)];

        // A battle and a new formation give the same units another army object.
        SeenArmy[] formerArmies = [.. _seenArmies.Where(seen => !Array.Exists(detectedArmies, detected => detected.Army == seen.Army))];
        foreach ((Army army, int[] detectedUnits) in detectedArmies)
        {
            int number = FindNumber(army, detectedUnits: detectedUnits, seenArmies: seenArmies, formerArmies: formerArmies);
            seenArmies.Add(new SeenArmy(army, Number: number, UnitIds: [.. detectedUnits.Select(index => army.Units[index].UnitId)]));
            SeatContact contact = ContactOf(army, number: number, detectedUnits: detectedUnits);
            if (!_contacts.TryGetValue(number, out SeatContact? known) || !known.Units.SequenceEqual(contact.Units) || known with { Units = contact.Units } != contact)
            {
                _contacts[number] = contact;
            }
        }

        foreach (SeatContact contact in _contacts.Values.ToArray())
        {
            if (HasNumber(seenArmies, number: contact.Number))
            {
                continue;
            }

            int age = Map.Day - contact.SeenDay;
            bool isOver = contact.IsSeen
                // An army that was there before a battle and is not there after it fell, and one whose units now stand in another army joined that one.
                ? hadBattle || HasJoined(contact.Number, seenArmies: seenArmies)
                : contact.HasLeft ? age > LeftContactDays : age > OldSightingDays && !IsInside(contact.Place);
            if (isOver)
            {
                _ = _contacts.Remove(contact.Number);
            }
            else if (contact.IsSeen || (!contact.HasLeft && IsSeen(contact.Place)))
            {
                _contacts[contact.Number] = contact with { IsSeen = false, HasLeft = IsSeen(contact.Place) };
            }
        }

        _seenArmies = seenArmies;
    }

    private IEnumerable<Army> ForeignArmies()
        => from index in Enumerable.Range(0, count: Map.Players.Count)
           where index != Seat.Index
           from army in Map.Players.FindPlayer(index)?.Armies ?? Enumerable.Empty<Army>()
           where army.FindArmyHexSprite() is not null
           select army;

    private IEnumerable<(Army Army, int[] DetectedUnits)> DetectedArmies()
        => from army in ForeignArmies()
           where IsSeen(army.Location)
           let detectedUnits = DetectedUnits(army)
           where detectedUnits.Length != 0
           select (army, detectedUnits);

    private int[] DetectedUnits(Army army) => [.. Enumerable.Range(0, count: army.Units.Count).Where(index => army.ConcealedUnits.IsEmpty || !army.GetUnitConcealedForPlayer(index, player: Seat))];

    // An army that the seat follows with the eyes, one with a hero of the same name, or one that stands where the seat
    // left an army of the same player. Another army is new.
    private int FindNumber(Army army, int[] detectedUnits, List<SeenArmy> seenArmies, SeenArmy[] formerArmies)
    {
        if (_seenArmies.Find(seen => seen.Army == army) is { Army: not null, Number: var number } && _contacts.ContainsKey(number))
        {
            return number;
        }

        if (Array.Find(formerArmies, former => !HasNumber(seenArmies, number: former.Number) && detectedUnits.Any(index => former.UnitIds.Contains(army.Units[index].UnitId))) is { Army: not null, Number: var formerNumber } && _contacts.ContainsKey(formerNumber))
        {
            return formerNumber;
        }

        int player = PlayerIdExtensions.ToOriginal(army.Player);
        string[] heroes = [.. detectedUnits.Select(index => army.Units[index]).OfType<Hero>().Select(static hero => hero.GetName())];
        SeatContact[] candidates = [.. _contacts.Values.Where(contact => contact.Player == player && !HasNumber(seenArmies, number: contact.Number) && !HasNumber(_seenArmies, number: contact.Number))];
        SeatContact? sameHero = candidates.Where(contact => contact.Units.Any(unit => unit.IsHero && heroes.Contains(unit.Name))).OrderByDescending(static contact => contact.SeenDay).FirstOrDefault();
        return (sameHero ?? candidates.FirstOrDefault(contact => !contact.HasLeft && contact.Place == army.Location))?.Number ?? _nextContact++;
    }

    private static bool HasNumber(List<SeenArmy> armies, int number) => armies.Exists(seen => seen.Number == number);

    private bool HasJoined(int number, List<SeenArmy> seenArmies)
        => _seenArmies.Find(seen => seen.Number == number).UnitIds is { } unitIds && seenArmies.Exists(seen => seen.UnitIds.Any(unitIds.Contains));

    private SeatContact ContactOf(Army army, int number, int[] detectedUnits) => new()
    {
        Number = number,
        Player = PlayerIdExtensions.ToOriginal(army.Player),
        Place = army.Location,
        SeenDay = Map.Day,
        IsSeen = true,
        WouldTalk = WouldTalk(army, detectedUnits: detectedUnits),
        Units = [.. detectedUnits.Select(index => UnitOf(army.Units[index]))],
    };

    private static SeatContactUnit UnitOf(Troop troop)
        => new(troop.GetName(), IsHero: troop is Hero, HitPoints: troop.GetHitPoints(), Attack: troop.GetAttack(), Defense: troop.GetDefense(), Moves: troop.Moves, MoveTypes: troop.MoveTypes);

    private int CountBattles() => Battles().Count();

    /// <summary>The battles in the event list of the seat, the oldest first.</summary>
    public IEnumerable<CombatEventLog> Battles()
    {
        EventLogbook logbook = Player.EventLogbook;
        return Enumerable.Range(0, count: logbook.Count).Select(index => logbook[index]).OfType<CombatEventLog>();
    }

    // A foreign army that comes near, or nearer than it was, ends the journey. The seat decides again.
    private void StopJourneys()
    {
        foreach (ref SeatJourney journey in CollectionsMarshal.AsSpan(_journeys))
        {
            if (journey is { StopReason: null, IsUnderWay: false } && FindAlarm(journey) is { } contact)
            {
                journey = journey with { StopReason = AlarmText(contact) };
            }
        }
    }

    /// <summary>A hostile army that came near the units since the seat gave their order, or null.</summary>
    public SeatContact? FindAlarm(SeatJourney journey) => _contacts.Values.FirstOrDefault(contact
        => contact.IsSeen && IsHostile(contact.Player) && Distance(contact.Place, second: journey.Place) is var distance && distance <= AlarmRadius
        && journey.KnownArmies.All(army => army.Number != contact.Number || distance < Distance(army.Place, second: journey.Place)));

    public static string AlarmText(SeatContact contact) => string.Format(CultureInfo.InvariantCulture, format: SeatText.StoppedByContact, contact.Number, contact.Place.X, contact.Place.Y);

    /// <summary>The field where all the units stand in one army, or null.</summary>
    public MapCoordinate? FindUnits(IReadOnlyCollection<SeatUnit> units)
        => Player.Armies.FirstOrDefault(army => units.All(unit => army.Units.FindId(unit.Id) is not null)) is { } army && army.FindArmyHexSprite() is not null ? army.Location : null;

    public bool IsSeen(MapField field) => !Map.FogEnabled || field.FogCount != 0;

    /// <param name="UnitIds">The units that the seat detected.</param>
    // Equals and GetHashCode throw so a hash of this value cannot take an identity hash on the game thread (issue 417).
    private readonly record struct SeenArmy(Army Army, int Number, int[] UnitIds)
    {
        public bool Equals(SeenArmy other)
            => throw new NotSupportedException("SeenArmy does not support value equality or identity hashing (issue 417).");

        public override int GetHashCode()
            => throw new NotSupportedException("SeenArmy does not support identity hashing on the game thread (issue 417).");
    }
}
