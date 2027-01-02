using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Aow.Engine.Collections;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World;
using Aow.Game.World.Hexes;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Rtl;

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

    /// <summary>More characters of the own notes are cut off.</summary>
    internal const int LongestNotes = 400;

    private readonly SeatGround[][] _ground;
    private readonly SortedDictionary<int, SeatSite> _sites = [];
    private readonly Dictionary<MapCoordinate, int> _siteNumbers = [];
    private readonly SortedDictionary<int, SeatContact> _contacts = [];
    private readonly Dictionary<MapCoordinate, IReadOnlyList<FieldLink>> _bridgeLinks = [];
    private readonly List<SeatJourney> _journeys = [];
    private readonly List<SeatEndedGoal> _endedGoals = [];
    private readonly List<SeatClosedGoal> _closedGoals = [];
    private readonly List<SeatAsking> _askings = [];
    private readonly SortedDictionary<int, SeatBag> _bags = [];
    private readonly SortedDictionary<int, SeatIce> _ice = [];

    // The own turn of the newest observation. Ice that is new in the next one was made since then.
    private int? _observedTurn;
    private int _nextBag = 1;
    private IReadOnlyList<int> _unitsBeforeJoin = [];
    private int _nextSite = 1;
    private int _nextContact = 1;

    // The armies that the seat saw at the last observation. Between two observations a human player follows a moving
    // army with the eyes, so it keeps its number, and the player sees when it joins another one.
    private List<SeenArmy> _seenArmies = [];
    private int? _newestBattle;

    /// <summary>Starts to watch.</summary>
    /// <param name="previous">What the seat knew when the game was saved. Without it the seat starts with the explored map.</param>
    public SeatScout(StrategicMap map, PlayerId seat, SeatSightings? previous = null)
    {
        Map = map;
        Seat = seat;
        MapContainer container = map.MapContainer;
        _ground = [.. Enumerable.Range(0, count: container.LevelCount).Select(_ => new SeatGround[container.Width * container.Height])];
        _newestBattle = FindNewestBattle();

        // The scout lives as long as its map, and so does this player.
        Player.MagicControl.SpellCast += (_, cast) => Cast = Cast is { } mark && mark.Caster == cast.Caster.UnitId && mark.Spell == cast.Spell.Value ? mark with { IsDone = true } : Cast;
        if (previous is null)
        {
            return;
        }

        _nextSite = previous.NextSiteNumber;
        _nextContact = previous.NextContactNumber;
        ToldEvent = previous.ToldEvent;
        UntoldEvents = previous.UntoldEvents;
        ToldArmies = previous.ToldArmies;
        ToldHealth = previous.ToldHealth;
        OrderEvent = previous.OrderEvent;
        Find = previous.Find;
        Cast = previous.Cast;
        Notes = previous.Notes;
        _askings.AddRange(previous.Askings);
        Proposals = previous.Proposals;
        _unitsBeforeJoin = previous.UnitsBeforeJoin;
        _nextBag = previous.NextBagNumber;
        foreach (SeatBag bag in previous.Bags)
        {
            _bags.Add(bag.Number, value: bag);
        }

        _observedTurn = previous.Turn;
        foreach (SeatIce ice in previous.Ice)
        {
            _ice.Add(IndexOf(ice.Place), value: ice);
        }

        // A save in the middle of a walk finds the units behind their last order.
        _endedGoals.AddRange(previous.EndedGoals);
        _closedGoals.AddRange(previous.ClosedGoals);
        _journeys.AddRange(previous.Journeys.Select(journey => FindUnits(journey.Group.Units) is { } place ? journey with { Place = place } : journey));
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

    /// <summary>The goals that ended since the newest answered view, the oldest first.</summary>
    public IReadOnlyList<SeatEndedGoal> EndedGoals => _endedGoals;

    /// <summary>The item bags on the ground in the order of their numbers.</summary>
    public IReadOnlyCollection<SeatBag> Bags => _bags.Values;

    /// <summary>The passages that the seat can use: the ones where it knows the ground at both ends.</summary>
    public IEnumerable<FieldLink> Links => _bridgeLinks.Values.SelectMany(static links => links).Concat(_sites.Values.SelectMany(static site => site.Links))
        .Where(link => GroundAt(link.Source).IsKnown && GroundAt(link.Target).IsKnown);

    /// <summary>The newest event at the newest answered view, or null before the first answer.</summary>
    public int? ToldEvent { get; private set; }

    /// <summary>The older events that no text showed yet.</summary>
    public IReadOnlyList<int> UntoldEvents { get; private set; } = [];

    /// <summary>The own armies under the names of the newest answered view.</summary>
    public IReadOnlyList<SeatGroup> ToldArmies { get; private set; } = [];

    /// <summary>The hit points of the own units at the newest answered view.</summary>
    public IReadOnlyList<SeatHealth> ToldHealth { get; private set; } = [];

    /// <summary>The newest event when the newest order started.</summary>
    public int OrderEvent { get; private set; }

    /// <summary>The newest entry of the event list of the seat, or 0.</summary>
    public int NewestEvent => SeatNews.FindNewestEvent(Player) ?? 0;

    /// <summary>What the search of the newest order found, or null before it is won.</summary>
    public SeatFind? Find { get; set; }

    /// <summary>What the seat wrote down for itself, or null. Each view has it.</summary>
    public string? Notes { get; private set; }

    /// <summary>The cast that the newest order started, or null.</summary>
    public SeatCastMark? Cast { get; set; }

    /// <summary>The offers between the seat and the other players in the last days, as the newest look found them.</summary>
    public IReadOnlyList<SeatProposal> Proposals { get; private set; } = [];

    /// <summary>The multi-step order that the game carries out now.</summary>
    public SeatErrand? Errand { get; set; }

    public SeatSightings Sightings => new()
    {
        Day = Map.Day,
        NextSiteNumber = _nextSite,
        NextContactNumber = _nextContact,
        ToldEvent = ToldEvent,
        UntoldEvents = UntoldEvents,
        ToldArmies = ToldArmies,
        ToldHealth = ToldHealth,
        OrderEvent = OrderEvent,
        Find = Find,
        Cast = Cast,
        Notes = Notes,
        UnitsBeforeJoin = _unitsBeforeJoin,
        Askings = [.. _askings],
        Proposals = Proposals,
        Sites = [.. _sites.Values],
        Contacts = [.. _contacts.Values],
        Journeys = [.. _journeys],
        EndedGoals = [.. _endedGoals],
        ClosedGoals = [.. _closedGoals],
        Bags = [.. _bags.Values],
        NextBagNumber = _nextBag,
        Ice = [.. _ice.Values],
        Turn = _observedTurn,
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

    /// <summary>
    /// What units of the seat can do at the walls of the place, or null when the seat knows of none. The battle itself
    /// gives the answer, with the defenders that the seat sees. Somebody whom it saw there earlier counts as one of whom
    /// it knows nothing.
    /// </summary>
    public WallOutlook? FindWallOutlook(SeatSite site, IReadOnlyList<Troop> units)
    {
        SeatContact[] guards = [.. _contacts.Values.Where(contact => !contact.HasLeft && site.Fields.Contains(contact.Place))];
        return site is not { HasWalls: true, IsGuarded: true } || site.Owner == Seat.Index
            ? null
            : FastBattle.ReadWallOutlook(
                Map,
                attackers: units,
                defenders: Array.Exists(guards, static guard => !guard.IsSeen)
                    ? null
                    : [.. guards.Select(guard => SeatUnits.FindArmy(Map, location: guard.Place)?.Army).OfType<Army>().SelectMany(army => DetectedUnits(army).Select(index => army.Units[index]))],
                place: site.Place);
    }

    /// <summary>What a view says about units that the walls of the place hold up, or an empty text.</summary>
    public string WallText(SeatSite site, IReadOnlyList<Troop> units)
    {
        if (FindWallOutlook(site, units: units) is not { BreakerCount: 0 } outlook)
        {
            return "";
        }

        int fighterCount = outlook.CrosserCount + outlook.ReacherCount;
        return fighterCount != 0
            ? outlook.HeldUpCount == 0 ? "" : $", {string.Format(CultureInfo.InvariantCulture, format: SeatText.FewPassWalls, arg0: fighterCount, arg1: units.Count)}"
            : FindGarrison(site) is null && FastBattle.ReadWallOutlook(Map, attackers: units, defenders: null, place: site.Place).HasBattle
            ? $", {SeatText.NobodyPassesEmptyWalls}"
            : $", {SeatText.NobodyPassesWalls}";
    }

    public SeatBag? FindBag(int number) => _bags.GetValueOrDefault(number);

    public SeatBag? FindBag(MapCoordinate place) => _bags.Values.FirstOrDefault(bag => bag.Place == place);

    public SeatContact? FindContact(int number) => _contacts.GetValueOrDefault(number);

    /// <summary>The ground of a level as the seat saw it last, row by row.</summary>
    public ReadOnlySpan<SeatGround> GroundOf(int level) => _ground[level];

    /// <summary>The first day on which the magic ice of the field can be gone when the turn of the seat starts, or null when only its maker knows.</summary>
    public int? FindIceMeltDay(MapCoordinate place) => _ice.TryGetValue(IndexOf(place), out SeatIce ice) ? Map.Day + ice.TurnsToMelt(Player.Day) : null;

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
        Drop(journey.Group.Units);
        _journeys.Add(journey);
    }

    /// <summary>Ends a goal, and the next view says it.</summary>
    /// <param name="isWaiting">Whether the end of the turn waits for the seat once.</param>
    public void EndGoal(SeatJourney journey, string reason, bool isWaiting)
    {
        _ = _journeys.RemoveAll(known => known.Group.IsSame(journey.Group));
        _endedGoals.Add(new SeatEndedGoal($"{journey.Group.Name} {journey.Group.Units[0].Name}", Goal: SeatGoals.NameOf(journey), Reason: reason, IsWaiting: isWaiting));
    }

    /// <summary>Keeps a goal that ended for good, so that the seat does not give it again on this day.</summary>
    public void CloseGoal(SeatJourney journey, SeatStop stop)
    {
        _ = _closedGoals.RemoveAll(closed => closed.Day != Map.Day);
        _closedGoals.Add(new SeatClosedGoal(journey.Group, Kind: journey.Goal!.Kind, Target: journey.Target with { Owner = FindSite(journey.Target.Site)?.Owner }, Stop: stop.Kind, Reason: stop.Text, Day: Map.Day));
    }

    /// <summary>The same goal when it ended for good today and its reason still holds for these units, or null.</summary>
    public SeatClosedGoal? FindClosedGoal(SeatGoalKind kind, SeatTarget target, IReadOnlyList<SeatUnit> units)
        => _closedGoals.Find(closed => closed.Day == Map.Day && closed.Kind == kind && (kind == SeatGoalKind.Explore || (closed.Target.Site, closed.Target.Place) == (target.Site, target.Place))
            && units.All(closed.Group.Includes) && SeatGoals.IsStillClosed(this, closed: closed, units: units));

    /// <summary>Whether the army lost hit points or a unit since the newest answered view.</summary>
    public bool IsHurt(Army army)
    {
        SeatGroup group = SeatGroup.Of(army);
        return army.Units.Any(troop => ToldHealth.Any(told => told.Unit == troop.UnitId && told.HitPoints > troop.GetHitPoints()))
            || ToldArmies.Any(told => told.CountShared(group) != 0 && CountAlive(told.Units) != told.Units.Count);
    }

    /// <summary>The goals that ended and hold the end of the turn. They do that once.</summary>
    public IReadOnlyList<string> ReportEndedGoals()
    {
        string[] texts = [.. _endedGoals.Where(static goal => goal.IsWaiting).Select(static goal => goal.Text)];
        foreach (ref SeatEndedGoal goal in CollectionsMarshal.AsSpan(_endedGoals))
        {
            goal = goal with { IsWaiting = false };
        }

        return texts;
    }

    /// <summary>Gives the units to an order of the seat. The next view names each goal that ends with it.</summary>
    public void TakeUnits(IReadOnlyCollection<SeatUnit> units, string reason = SeatText.GoalLostUnits)
    {
        SeatJourney[] goals = [.. _journeys.Where(static journey => journey.Goal is not null)];
        Drop(units);
        foreach (SeatJourney goal in goals.Where(goal => !_journeys.Exists(journey => goal.Group.CountShared(journey.Group) != 0)))
        {
            EndGoal(goal, reason: reason, isWaiting: false);
        }
    }

    /// <summary>
    /// Forgets each journey that has one of the units. A goal stays with the others when they are at least half of its
    /// group, so an order for one scout does not end the goal of an army.
    /// </summary>
    public void Drop(IReadOnlyCollection<SeatUnit> units)
    {
        SeatGroup gone = new([.. units]);
        for (int i = _journeys.Count - 1; i >= 0; i--)
        {
            SeatJourney journey = _journeys[i];
            SeatUnit[] others = [.. journey.Group.Units.Where(unit => !gone.Includes(unit))];
            if (others.Length == journey.Group.Units.Count)
            {
                continue;
            }

            if (journey.Goal is not null && others.Length * 2 >= journey.Group.Units.Count)
            {
                _journeys[i] = journey with { Group = new SeatGroup(others) };
            }
            else
            {
                _journeys.RemoveAt(i);
            }
        }
    }

    /// <summary>Forgets each journey whose units walk. Nothing is under way when no order runs.</summary>
    public void DropWalkers() => _ = _journeys.RemoveAll(static journey => journey.IsUnderWay);

    /// <summary>Ends each walk where the units stand now. The journey keeps its target, and the next end of the turn walks the rest of the day.</summary>
    public void RestWalkers()
    {
        foreach (ref SeatJourney journey in CollectionsMarshal.AsSpan(_journeys))
        {
            journey = journey.IsUnderWay ? journey with { IsUnderWay = false, WalkedDay = null } : journey;
        }

        PlaceJourneys();
    }

    // The field of a journey is the one of its units, whoever moved them. Units that are not together anymore stop, and
    // the seat reads it. A goal goes on with the largest part. Nobody is on the way when none of them lives. The order
    // that moves the units does this itself.
    internal void PlaceJourneys()
    {
        foreach (SeatJourney journey in _journeys.Where(journey => !journey.IsUnderWay && CountAlive(journey.Group.Units) == 0).ToArray())
        {
            if (journey.Goal is null)
            {
                _ = _journeys.Remove(journey);
            }
            else
            {
                EndGoal(journey, reason: SeatText.GoalGroupIsGone, isWaiting: false);
            }
        }

        foreach (ref SeatJourney journey in CollectionsMarshal.AsSpan(_journeys))
        {
            if (journey.IsUnderWay)
            {
                continue;
            }

            if (FindUnits(journey.Group.Units) is not { } place)
            {
                if (journey.Goal is not null && FindLargestPart(journey.Group) is { } army)
                {
                    journey = journey with { Group = journey.Group.Within(army), Place = army.Location };
                    continue;
                }

                journey = journey.StopReason is null ? journey with { StopReason = SeatText.UnitsAreApart } : journey;
            }
            else if (place != journey.Place)
            {
                journey = journey with { Place = place };
            }
        }
    }

    public SeatJourney? FindJourney(IReadOnlyList<SeatUnit> units) => _journeys.Find(journey => journey.Group.IsSame(new SeatGroup(units)));

    /// <summary>The own army with the most units of the group, or null when none of them lives.</summary>
    public Army? FindLargestPart(SeatGroup group)
        => Player.Armies.Where(static army => army.FindArmyHexSprite() is not null).Select(static army => (Army: army, Group: SeatGroup.Of(army)))
            .Where(part => part.Group.CountShared(group) != 0)
            .OrderByDescending(part => part.Group.CountShared(group)).ThenBy(static part => part.Group.Number)
            .FirstOrDefault().Army;

    /// <summary>How many of the units live.</summary>
    public int CountAlive(IReadOnlyCollection<SeatUnit> units) => Player.Armies.Sum(army => units.Count(unit => army.Units.FindId(unit.Id) is not null));

    /// <summary>
    /// Notes that the seat answered its view, so it knows the events, the stops and the names of that view. A view that
    /// nobody answered tells them again, also after a load, and so does one that had no room for an event.
    /// </summary>
    public void MarkTold(SeatNews news)
    {
        UntoldEvents = news.UntoldEvents;
        ToldEvent = news.NewestEvent ?? ToldEvent ?? 0;
        ToldArmies = [.. Player.Armies.Select(SeatGroup.Of)];
        ToldHealth = [.. Player.Armies.SelectMany(static army => army.Units).Select(static troop => new SeatHealth(troop.UnitId, HitPoints: troop.GetHitPoints()))];
        _endedGoals.RemoveRange(0, count: news.EndedGoalCount);
        foreach (ref SeatJourney journey in CollectionsMarshal.AsSpan(_journeys))
        {
            journey = journey.StopReason is null ? journey : journey with { IsStopShown = true };
            journey = journey.Goal is null ? journey : SeatGoals.Agree(this, journey: journey);
        }
    }

    /// <summary>Keeps new notes of the seat in the place of the old ones. Without a word the old ones stay.</summary>
    public void KeepNotes(string? text) => Notes = CleanNotes(text) ?? Notes;

    /// <summary>The notes on one line without control signs, cut after the longest count of whole characters, or null when nothing is left.</summary>
    internal static string? CleanNotes(string? text)
    {
        string plain = string.Concat((text ?? "").EnumerateRunes().Select(static character => Rune.IsControl(character) || Rune.IsWhiteSpace(character) ? " " : character.ToString()));
        string notes = string.Join(' ', value: plain.Split(' ', options: StringSplitOptions.RemoveEmptyEntries));
        return notes.Length == 0 ? null : DelphiStrings.TrimRight(string.Concat(notes.EnumerateRunes().Take(LongestNotes)));
    }

    /// <summary>Notes that an order starts.</summary>
    public void MarkOrder()
    {
        OrderEvent = NewestEvent;
        Find = null;
        Cast = null;
        _unitsBeforeJoin = [];
    }

    /// <summary>Notes that the seat agrees with somebody who wants to join. <see cref="FindJoined"/> then tells who did.</summary>
    public void MarkAgreement() => _unitsBeforeJoin = [.. Player.Armies.SelectMany(static army => army.Units).Select(static troop => troop.UnitId)];

    /// <summary>Everybody who joined since the agreement of the newest order, also a unit that the seat did not detect before.</summary>
    public IReadOnlyList<SeatUnit> FindJoined()
        => _unitsBeforeJoin.Count == 0
            ? []
            : [.. Player.Armies.SelectMany(static army => army.Units).Where(troop => !_unitsBeforeJoin.Contains(troop.UnitId)).Select(static troop => new SeatUnit(troop.UnitId, Name: troop.GetName()))];

    /// <summary>Keeps what the window of a talk said. It counts on that day.</summary>
    public void NoteAsking(SeatAsking asking)
    {
        _ = _askings.RemoveAll(known => (known.Contact, known.Site) == (asking.Contact, asking.Site) || known.Day != asking.Day);
        _askings.Add(asking);
    }

    /// <summary>What the army asks for now, or null when nobody of it talks to the seat.</summary>
    public SeatTerms? FindTerms(SeatContact contact)
        => contact is { IsSeen: true, WouldTalk: true } && SeatUnits.FindArmy(Map, location: contact.Place)?.Army is { } army
            ? TermsOf([.. DetectedUnits(army).Select(index => army.Units[index]).Where(troop => troop.CanJoin(Seat))], gold: 0, contact: contact.Number, site: null)
            : null;

    /// <summary>The same for a town with everybody in it.</summary>
    public SeatTerms? FindTerms(SeatSite site)
    {
        if (site is not { IsSeen: true, WouldTalk: true } || Map.MapContainer.GetField(site.Place.X, site.Place.Y, site.Place.MapLevel).FindNoneTransparentHexSprite<City>() is not { } city)
        {
            return null;
        }

        Troop[] guards = [.. GuardsOf(city)];
        return TermsOf(guards, gold: guards.Length == 0 ? 0 : city.TownJoinAmount(Seat), contact: null, site: site.Number);
    }

    private SeatTerms? TermsOf(Troop[] joiners, int gold, int? contact, int? site)
    {
        SeatTerms terms = new(gold + joiners.Sum(troop => troop.JoinAmount(Seat)), Joiners: [.. joiners.Select(static troop => new SeatUnit(troop.UnitId, Name: troop.GetName()))]);
        return _askings.Find(asking => asking.Day == Map.Day && (asking.Contact, asking.Site) == (contact, site)) is not { } asked ? terms : asked.Gold is { } price ? terms with { Gold = price } : null;
    }

    /// <summary>The own structure at the place, or null.</summary>
    public PlayerStructure? FindOwnStructure(MapCoordinate place)
        => Enumerable.Range(0, count: Player.Structures.Count).Select(index => Player.Structures[index]).FirstOrDefault(structure => PlaceOf(structure) == place);

    /// <summary>Looks at the map. It changes nothing in the game.</summary>
    public void Observe()
    {
        // In a hot seat game the screen shows the other player, and a battle hides the map.
        if (Map.SeatedPlayer != Seat || Map.CombatMap is not null)
        {
            return;
        }

        ObserveGround();
        _observedTurn = Player.Day;
        ObserveSites();
        ObserveArmies();
        ObserveBags();
        Proposals = SeatDiplomacy.ReadProposals(this);
        PlaceJourneys();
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
                ObserveIce(field, ground: ref known[(field.HexY * container.Width) + field.HexX]);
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

    // The seat knows what its own magic froze, also where it does not look now. A field out of sight keeps its record
    // until no ice of that age is left, because somebody else can melt it there without a word.
    private void ObserveIce(MapField field, ref SeatGround ground)
    {
        FrozenWaterHexSprite? ice = SeatIceRules.FindMagicIce(field);
        int index = IndexOf(field.MapCoordinate);
        if (ice is not null && ice.CasterPlayer == Seat)
        {
            int turn = Player.Day, passedCount = turn - (_observedTurn ?? turn);
            if (!_ice.TryGetValue(index, out SeatIce known) || known.DaysRemaining - passedCount != ice.DaysRemaining)
            {
                // What changed after the last look was made since then. Without an older look nobody knows the turn, and
                // the ice can melt at the next one.
                _ice[index] = field.FindArmyHexSprite()?.Army is { } army && army.Player == Seat && army.Units.Any(static troop => troop.GetAbilityEnabled(AbilityId.PathOfFrost))
                    ? SeatIce.UnderFrostWalker(field.MapCoordinate, turn: turn, daysRemaining: ice.DaysRemaining)
                    : new SeatIce(field.MapCoordinate, MadeTurn: _observedTurn ?? (turn - 1), DaysRemaining: ice.DaysRemaining);
                ground = ground.Frozen ?? ground;
            }
            else if (passedCount != 0)
            {
                _ice[index] = known with { DaysRemaining = ice.DaysRemaining };
            }
        }
        else if (_ice.Count != 0 && _ice.TryGetValue(index, out SeatIce old) && (IsSeen(field) || old.IsOver(Player.Day)))
        {
            _ = _ice.Remove(index);
            ground = ground.Thawed ?? ground;
        }
    }

    private int IndexOf(MapCoordinate place) => (((place.MapLevel * Map.MapContainer.Height) + place.Y) * Map.MapContainer.Width) + place.X;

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

            // The list of its own places tells a player everything about one of them, also about one that it never saw.
            bool isSeen = !Map.FogEnabled || !structure.Fogged || OwnerOf(structure) == Seat.Index;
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
            bool isSeen = !Map.FogEnabled || !structure.Fogged || OwnerOf(structure) == Seat.Index;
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
                || known.IsSearched != IsSearched(structure) || known.Name != structure.GetName() || known.WouldTalk != WouldTalk(structure) || known.CropCount != CountCrops(structure, known: known) || known.Yield != YieldOf(structure, cropCount: CountCrops(structure, known: known)) || !LinksOf(structure).SequenceEqual(known.Links)
            : known.IsSeen;

    /// <summary>
    /// The sites of the map at their places, as a base for <see cref="SeatPack"/>. A record of an older build takes each
    /// member that it lacks from here, so what a person does not see is left open. The pay of any other place than a town
    /// or a farm is the one of its kind.
    /// </summary>
    public IReadOnlyDictionary<MapCoordinate, SeatSite> SitesOfMap()
    {
        Dictionary<MapCoordinate, SeatSite> sites = [];
        for (int i = 0; i < Map.StructureControl.Count; i++)
        {
            Structure structure = Map.StructureControl[i]!;
            _ = structure.Status.Contains(MapObjectStatuses.PlacedOnMap) && sites.TryAdd(PlaceOf(structure), value: SiteOf(structure, number: 0) with { SeenDay = null, IsSeen = false, WouldTalk = false, CropCount = 0, Yield = FixedYieldOf(structure) });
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

    private SeatSite SiteOf(Structure structure, int number) => SiteOf(structure, number: number, cropCount: CountCrops(structure, known: FindSite(number)));

    private SeatSite SiteOf(Structure structure, int number, int cropCount) => new()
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
        CropCount = cropCount,
        Yield = YieldOf(structure, cropCount: cropCount),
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
        Yield = FixedYieldOf(structure),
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

    // A crop field shows itself to everybody who sees the field. A look at a part of the fields takes none away that the seat knew.
    private int CountCrops(Structure structure, SeatSite? known)
        => structure is not PlayerCropStructure farm
            ? 0
            : farm.CropFields.Count(IsSeen) is var count && known is not null && count < known.CropCount && !farm.LandForCrops.All(IsSeen) ? known.CropCount : count;

    private SeatYield YieldOf(Structure structure, int cropCount)
        => structure is PlayerStructure { RebuildInfo: var (gold, days) } place
            ? new SeatYield(place.PayWithoutWork(cropCount), Power: place.PowerFor(Seat), CanChange: place is PlayerCropStructure, RebuildGold: gold, RebuildDays: days)
            : default;

    // The same for a place that nobody looked at. Its kind says all of it, or it stays unknown.
    private SeatYield? FixedYieldOf(Structure structure) => structure is PlayerCropStructure ? null : YieldOf(structure, cropCount: 0);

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

        Troop[] guards = [.. GuardsOf(city)];
        return FieldsOf(city).All(IsSeen) && (guards.Length == 0 ? Map.Races.GetRace(city.Race).GetPlayerRelation(Seat).IsWellDisposed : Array.TrueForAll(guards, guard => guard.CanJoin(Seat)));
    }

    private IEnumerable<Troop> GuardsOf(City city)
        => FieldsOf(city).Where(IsSeen).Select(field => SeatUnits.FindArmy(Map, location: field)?.Army).OfType<Army>().SelectMany(army => DetectedUnits(army).Select(index => army.Units[index]));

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
        CombatData[] battles = [.. Battles().Where(battle => battle.Id > (_newestBattle ?? int.MinValue)).Select(static battle => battle.Logbook.FinalData)];
        _newestBattle = FindNewestBattle() ?? _newestBattle;
        List<SeenArmy> seenArmies = [];
        (Army Army, int[] DetectedUnits)[] detectedArmies = [.. ByPlace(DetectedArmies(), placeOf: static seen => seen.Army.Location)];
        SeatGroup[] groups = [.. detectedArmies.Select(seen => GroupOf(seen.Army, detectedUnits: seen.DetectedUnits))];
        int?[] numbers = FindNumbers([.. detectedArmies.Select(static seen => seen.Army)], groups: groups);
        for (int i = 0; i < detectedArmies.Length; i++)
        {
            (Army army, int[] detectedUnits) = detectedArmies[i];
            int number = numbers[i] ?? _nextContact++;
            seenArmies.Add(new SeenArmy(army, Number: number, Group: groups[i]));
            SeatContact? known = _contacts.GetValueOrDefault(number);
            SeatContact contact = ContactOf(army, number: number, detectedUnits: detectedUnits) with
            {
                FirstDay = known is null ? Map.Day : known.FirstDay ?? known.SeenDay,
                HasMoved = known is not null && (known.HasMoved || known.HasLeft || known.Place != army.Location),
            };
            if (known is null || !known.Units.SequenceEqual(contact.Units) || known with { Units = contact.Units } != contact)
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

            SeatContactUnit[] missingUnits = contact.IsSeen ? FindMissingUnits(contact, seenArmies: seenArmies, battles: battles) : [.. contact.Units];
            int age = Map.Day - contact.SeenDay;
            bool isOver = contact.IsSeen
                ? missingUnits.Length == 0
                : contact.HasLeft ? age > LeftContactDays : HasFallen(contact, battles: battles) || (age > OldSightingDays && !IsInside(contact.Place));
            if (isOver)
            {
                _ = _contacts.Remove(contact.Number);
                EndAlarms(contact, seenArmies: seenArmies);
            }
            else if (contact.IsSeen || (!contact.HasLeft && IsSeen(contact.Place)))
            {
                _contacts[contact.Number] = contact with { IsSeen = false, HasLeft = IsSeen(contact.Place), Units = missingUnits };
            }
        }

        _seenArmies = seenArmies;
    }

    // A bag lies on the field for everybody who sees the field. Its content shows itself to an army that stands there.
    private void ObserveBags()
    {
        Dictionary<MapCoordinate, ItemHexSprite> sprites = [];
        for (int i = 0; i < Map.ItemControl.Count; i++)
        {
            if (Map.ItemControl[i].Owner is ItemHSList { Sprite: { Owner: not null } sprite } list && IsSeen(list.Location))
            {
                _ = sprites.TryAdd(list.Location, value: sprite);
            }
        }

        foreach (SeatBag bag in _bags.Values.ToArray())
        {
            if (sprites.Remove(bag.Place, out ItemHexSprite? sprite))
            {
                IReadOnlyList<SeatUnit>? items = ContentOf(sprite) ?? bag.Items;
                if (!bag.IsSeen || bag.SeenDay != Map.Day || items?.SequenceEqual(bag.Items ?? []) == false)
                {
                    _bags[bag.Number] = bag with { IsSeen = true, SeenDay = Map.Day, Items = items };
                }
            }
            else if (IsSeen(bag.Place))
            {
                _ = _bags.Remove(bag.Number);
            }
            else if (bag.IsSeen)
            {
                _bags[bag.Number] = bag with { IsSeen = false };
            }
        }

        foreach ((MapCoordinate place, ItemHexSprite sprite) in ByPlace(sprites, placeOf: static entry => entry.Key))
        {
            int number = _nextBag++;
            _bags.Add(number, value: new SeatBag(number, Place: place, SeenDay: Map.Day, IsSeen: true, Items: ContentOf(sprite)));
        }

        IReadOnlyList<SeatUnit>? ContentOf(ItemHexSprite sprite)
            => SeatUnits.FindArmy(Map, location: sprite.Items.Location)?.Army.Player == Seat ? SeatItems.NamesOf(sprite.Items.OfType<Item>()) : null;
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

    // The group of the last observation when nothing changed, which is the usual case in each frame.
    private SeatGroup GroupOf(Army army, int[] detectedUnits)
    {
        SeatGroup? known = _seenArmies.Find(seen => seen.Army == army).Group;
        return known is not null && known.Units.Select(static unit => unit.Id).SequenceEqual(detectedUnits.Select(index => army.Units[index].UnitId))
            ? known
            : new SeatGroup([.. detectedUnits.Select(index => army.Units[index]).Select(static troop => new SeatUnit(troop.UnitId, Name: troop.GetName()))]);
    }

    // One matching of the armies in sight with the ones that the seat knew. Each number goes to one army at most.
    //
    // First the armies of the last observation, which the seat follows with the eyes: the most common units win. So a
    // part that splits off leaves the number with the larger part, and a number goes with the units when two armies
    // swap them. The army object decides only between equal counts.
    //
    // Then the remembered ones. A player knows such an army again by the field where it stood or by a hero, and the
    // field counts more. The names of the units decide between two of the same kind, because their ids say more than
    // a player sees.
    private int?[] FindNumbers(Army[] armies, SeatGroup[] groups)
    {
        int?[] numbers = new int?[armies.Length];
        HashSet<int> usedNumbers = [];

        // An unchanged group shares no unit with another one, so it is its own best partner.
        for (int i = 0; i < groups.Length; i++)
        {
            if (_seenArmies.Find(seen => ReferenceEquals(seen.Group, objB: groups[i])) is { Group: not null, Number: var number } && _contacts.ContainsKey(number))
            {
                numbers[i] = number;
                _ = usedNumbers.Add(number);
            }
        }

        int[] changed = [.. Enumerable.Range(0, count: armies.Length).Where(index => numbers[index] is null)];
        Assign(from index in changed
               from seen in _seenArmies
               where _contacts.ContainsKey(seen.Number)
               let sharedCount = seen.Group.CountShared(groups[index])
               let isSameObject = seen.Army == armies[index]
               where sharedCount != 0 || isSameObject
               orderby sharedCount descending, isSameObject descending, seen.Number, index
               select (index, seen.Number));
        Assign(from index in changed
               from contact in _contacts.Values
               where contact.Player == PlayerIdExtensions.ToOriginal(armies[index].Player) && !HasNumber(_seenArmies, number: contact.Number)
               let isSameField = !contact.HasLeft && contact.Place == armies[index].Location
               let hasSameHero = contact.Units.Any(unit => unit.IsHero && armies[index].Units.OfType<Hero>().Any(hero => hero.GetName() == unit.Name && groups[index].Includes(new SeatUnit(hero.UnitId, Name: unit.Name))))
               where isSameField || hasSameHero
               orderby isSameField descending, CountSharedNames(contact, current: groups[index]) descending, hasSameHero descending, contact.SeenDay descending, contact.Number, index
               select (index, contact.Number));
        return numbers;

        void Assign(IEnumerable<(int Index, int Number)> claims)
        {
            foreach ((int index, int number) in claims.ToArray())
            {
                if (numbers[index] is null && usedNumbers.Add(number))
                {
                    numbers[index] = number;
                }
            }
        }
    }

    private static int CountSharedNames(SeatContact contact, SeatGroup current)
        => contact.Units.GroupBy(static unit => unit.Name).Sum(known => Math.Min(known.Count(), val2: current.Units.Count(unit => unit.Name == known.Key)));

    private static bool HasNumber(List<SeenArmy> armies, int number) => armies.Exists(seen => seen.Number == number);

    // A journey that stopped for an army names it, and the army can be over before the seat reads that.
    private void EndAlarms(SeatContact contact, List<SeenArmy> seenArmies)
    {
        if (!contact.IsSeen || _seenArmies.Find(seen => seen.Number == contact.Number).Group is not { } group)
        {
            return;
        }

        (int? successor, string end) = seenArmies.Find(seen => seen.Group.CountShared(group) != 0) is { Group: not null, Number: var number }
            ? ((int?)number, string.Format(CultureInfo.InvariantCulture, format: SeatText.ContactJoined, arg0: number))
            : (null, Player.Armies.Any(army => group.Units.Any(unit => army.Units.FindId(unit.Id) is not null)) ? "" : SeatText.ContactFell);
        foreach (ref SeatJourney journey in CollectionsMarshal.AsSpan(_journeys))
        {
            if (journey.StopContact == contact.Number)
            {
                journey = journey with { StopContact = successor, StopEnd = end };
            }
        }
    }

    // The units of an army that went out of sight and that the seat still has to expect. A unit is out of it only when the
    // seat knows its end: it fell in a battle that the seat can read, or it stands in another army that the seat sees. One
    // that came through a battle has the hit points that the battle left it.
    private SeatContactUnit[] FindMissingUnits(SeatContact contact, List<SeenArmy> seenArmies, CombatData[] battles)
    {
        // Only an army that left before the first look after a load has no group here. Nobody saw its end.
        if (_seenArmies.Find(seen => seen.Number == contact.Number).Group is not { } group || group.Units.Count != contact.Units.Count)
        {
            return [.. contact.Units];
        }

        List<SeatContactUnit> missingUnits = [];
        foreach ((SeatUnit unit, SeatContactUnit known) in group.Units.Zip(contact.Units))
        {
            CombatUnit? fighter = battles.Reverse().SelectMany(UnitsOf).FirstOrDefault(fighter => fighter.Troop.UnitId == unit.Id);
            bool isKnown = fighter?.Status.Contains(CombatObjectStatuses.Destroyed) == true
                || seenArmies.Exists(seen => seen.Group.Includes(unit))
                || Player.Armies.Any(army => army.Units.FindId(unit.Id) is not null);
            if (!isKnown)
            {
                missingUnits.Add(fighter is null ? known : known with { HitPoints = fighter.HitPoints });
            }
        }

        return [.. missingUnits];
    }

    // Whether all who stood at the place of a remembered army fell in a battle that the seat can read.
    private static bool HasFallen(SeatContact contact, CombatData[] battles)
        => battles.Any(battle =>
        {
            CombatUnit[] units = [.. UnitsOf(battle).Where(unit => battle.Parties.ItemOrNull((byte)(unit.Position >>> 4))?.Location == contact.Place && unit.CombatPlayer is { } fighter && PlayerIdExtensions.ToOriginal(battle.Players.GetPlayers(fighter).Player) == contact.Player)];
            return units.Length != 0 && units.All(static unit => unit.Status.Contains(CombatObjectStatuses.Destroyed));
        });

    private static IEnumerable<CombatUnit> UnitsOf(CombatData battle)
        => Enumerable.Range(0, count: battle.Count).Select(index => battle[index]).OfType<CombatUnit>().Where(static unit => unit.TroopOrNull is not null);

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

    private int? FindNewestBattle() => Battles().Max(static battle => (int?)battle.Id);

    /// <summary>The battles in the event list of the seat, the oldest first.</summary>
    public IEnumerable<CombatEventLog> Battles()
    {
        EventLogbook logbook = Player.EventLogbook;
        return Enumerable.Range(0, count: logbook.Count).Select(index => logbook[index]).OfType<CombatEventLog>();
    }

    /// <summary>The newest battle of these units at the place since the event, or null. Others can fight there too, and their battle says nothing about an order.</summary>
    public CombatEventLog? FindBattle(MapCoordinate place, IReadOnlyList<SeatUnit> units, int afterEvent)
        => Battles().LastOrDefault(battle => battle.Id > afterEvent && battle.Logbook.FinalData is var data && data.Location == place && UnitsOf(data).Any(fighter => units.Any(unit => unit.Id == fighter.Troop.UnitId)));

    // A foreign army that comes near, or nearer than it was, ends the journey. The seat decides again.
    private void StopJourneys()
    {
        foreach (ref SeatJourney journey in CollectionsMarshal.AsSpan(_journeys))
        {
            if (journey is { StopReason: null, IsUnderWay: false } && FindAlarm(journey) is { } contact)
            {
                journey = journey with { StopReason = AlarmStop(contact).Text, StopContact = contact.Number, StopEnd = "" };
            }
        }
    }

    /// <summary>A hostile army that came near the units since the seat gave their order, or null.</summary>
    public SeatContact? FindAlarm(SeatJourney journey) => _contacts.Values.FirstOrDefault(contact
        => contact.IsSeen && IsHostile(contact.Player) && Distance(contact.Place, second: journey.Place) is var distance && distance <= AlarmRadius
        && journey.KnownArmies.All(army => army.Number != contact.Number || distance < Distance(army.Place, second: journey.Place)));

    /// <summary>The stop of units that such an army came near to.</summary>
    public static SeatStop AlarmStop(SeatContact contact)
        => new(SeatStopKind.EnemyNear, Text: string.Format(CultureInfo.InvariantCulture, format: SeatText.StoppedByContact, contact.Number, contact.Place.X, contact.Place.Y), Contact: contact.Number);

    /// <summary>The field where all the units stand in one army, or null.</summary>
    public MapCoordinate? FindUnits(IReadOnlyList<SeatUnit> units)
        => Player.Armies.FirstOrDefault(new SeatGroup(units).IsIn) is { } army && army.FindArmyHexSprite() is not null ? army.Location : null;

    public bool IsSeen(MapField field) => !Map.FogEnabled || field.FogCount != 0;

    /// <param name="Group">The units that the seat detected.</param>
    // Equals and GetHashCode throw so a hash of this value cannot take an identity hash on the game thread (issue 417).
    private readonly record struct SeenArmy(Army Army, int Number, SeatGroup Group)
    {
        public bool Equals(SeenArmy other)
            => throw new NotSupportedException("SeenArmy does not support value equality or identity hashing (issue 417).");

        public override int GetHashCode()
            => throw new NotSupportedException("SeenArmy does not support identity hashing on the game thread (issue 417).");
    }
}
