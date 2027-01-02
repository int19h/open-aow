using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;

namespace Aow.Game.Seats;

/// <summary>
/// Which foreign armies can attack a field before the seat has its next turn, and what can be there within two days, as
/// far as the seat knows.
/// </summary>
internal sealed class SeatDangers
{
    /// <summary>About the walk of one day. A foot soldier has 26 points, a rider has more, and a field of easy ground costs 3 or 4.</summary>
    private const int UnseenRadius = 10;

    /// <summary>A hostile army counts as near for this many days after the sighting. Its range grows each day.</summary>
    private const int LongestMemory = 3;

    private const int LongestThreatList = 4;

    /// <summary>The sums count the armies that can arrive in this many days.</summary>
    public const int SumDays = 2;

    /// <summary>An army that can be at something of the seat in this many days is near.</summary>
    private const int NearDays = 3;

    /// <summary>Unknown land is near when the seat never saw one field of this many around the place.</summary>
    private const int UnknownShare = 10;

    /// <summary>One side is stronger from this ratio on, and much stronger from the second one on.</summary>
    private const double StrongerRatio = 1.25, MuchStrongerRatio = 2.5;

    private readonly SeatScout _scout;
    private readonly SeatLand _land;
    private readonly SortedSet<int> _namedContacts = [];
    private readonly Dictionary<MapCoordinate, List<Threat>> _threats = [];
    private readonly Dictionary<int, int> _newerSightings = [];
    private readonly SortedSet<int> _nearContacts = [];

    public SeatDangers(SeatScout scout, SeatLand land)
    {
        _scout = scout;
        _land = land;

        // What the seat sees now comes first, then the newest sightings.
        List<SeatContact> counted = [];
        List<MapCoordinate> own = [.. scout.Player.Armies.Select(static army => army.Location), .. scout.Sites.Where(site => site.Owner == scout.Seat.Index).SelectMany(static site => site.Fields)];
        HashSet<(int Number, int SeenDay)> matches = [];
        foreach (SeatContact contact in scout.Contacts.Where(contact => scout.IsHostile(contact.Player) && scout.Map.Day - contact.SeenDay <= LongestMemory)
            .OrderByDescending(static contact => contact.IsSeen).ThenByDescending(static contact => contact.SeenDay).ThenBy(static contact => contact.Number))
        {
            // An army that the seat saw some days ago had more time.
            SeatWalker walker = SeatWalker.Of(contact);
            int range = walker.PointsEachDay * (scout.Map.Day - contact.SeenDay + 1);
            Dictionary<MapCoordinate, int> costs = [];
            land.Search(contact.Place, walker: walker, maximumCost: range + (walker.PointsEachDay * (NearDays - 1)), ignoresArmies: true, visit: (field, cost) =>
            {
                costs[field] = cost;
                return true;
            });
            if (counted.Find(newer => IsPerhapsSame(newer, older: contact) && CanWalkTo(newer) && !matches.Contains((newer.Number, contact.SeenDay))) is { } match)
            {
                // Two sightings of one day are two armies here, so a newer one stands for one of them only.
                _ = matches.Add((match.Number, contact.SeenDay));
                _newerSightings.Add(contact.Number, value: match.Number);
                continue;
            }

            counted.Add(contact);
            if (own.Exists(costs.ContainsKey))
            {
                _ = _nearContacts.Add(contact.Number);
            }

            foreach ((MapCoordinate field, int cost) in costs.Where(entry => entry.Value <= range + (walker.PointsEachDay * (SumDays - 1))))
            {
                if (!_threats.TryGetValue(field, out List<Threat>? threats))
                {
                    _threats.Add(field, value: threats = []);
                }

                threats.Add(new Threat(contact, IsTonight: cost <= range));
            }

            bool CanWalkTo(SeatContact newer)
                => land.NeighborsOf(newer.Place).Append(newer.Place).Any(field => costs.TryGetValue(field, out int cost) && cost <= walker.PointsEachDay * (newer.SeenDay - contact.SeenDay + 1));
        }
    }

    // A player knows an army without a hero again only by its units.
    private static bool IsPerhapsSame(SeatContact newer, SeatContact older)
        => !older.IsSeen && (newer.IsSeen || newer.SeenDay > older.SeenDay) && newer.Player == older.Player
            && newer.Units.CountBy(static unit => unit.Name).ToHashSet().SetEquals(older.Units.CountBy(static unit => unit.Name));

    /// <summary>The number of a newer sighting that is perhaps the same army, or null. The sums count only the newer one.</summary>
    public int? FindNewerSighting(SeatContact contact) => _newerSightings.TryGetValue(contact.Number, out int newer) ? newer : null;

    /// <summary>Whether the army, as the seat saw it in the last days, can be at an army or a place of the seat within three days.</summary>
    public bool IsNear(SeatContact contact) => _nearContacts.Contains(contact.Number);

    /// <summary>The foreign armies that the texts name.</summary>
    public IReadOnlySet<int> NamedContacts => _namedContacts;

    /// <summary>Starts a new draft of the view. Nothing of the older one counts.</summary>
    public void ForgetNames() => _namedContacts.Clear();

    /// <summary>The armies that can attack an army or a town here, or an empty text. An attack on any field of an own town is one on all of it.</summary>
    public string ReachText(MapCoordinate place)
    {
        SeatContact[] threats = ThreatsTo(place, isTonight: true);
        return threats.Length == 0 ? "" : $", reach {NamesOf(threats)}";
    }

    /// <summary>The leader of the seat on the map, or null. A scenario without leaders on the map takes them away on its first day.</summary>
    public static Leader? FindLeader(SeatScout scout) => scout.Player.Leader is { ArmyOwner: { } army } leader && army.FindArmyHexSprite() is not null ? leader : null;

    /// <summary>
    /// What can arrive at the leader and at each own town with an army within two days, against what stands there. The
    /// places without a known danger share one line. Independents that stood still since an earlier day are not in it.
    /// </summary>
    /// <param name="answers">The orders of the view that answer a danger.</param>
    public IReadOnlyList<string> SumLines(SeatAnswers answers)
    {
        List<string> lines = [.. FindLeader(_scout) is { ArmyOwner: { } army } && _scout.GroundAt(army.Location).IsMagicIce && SeatIceRules.LostUnits(army, group: TroopSelection.All(army)).Any(index => army.Units[index] == _scout.Player.Leader)
            ? [$"Danger for your leader:{SeatIceRules.StandText(_scout, army: army)}."]
            : Array.Empty<string>()];
        List<string> quietPlaces = [];
        foreach ((string name, MapCoordinate place, int? town) in GuardedPlaces())
        {
            string land = HasUnknownLandNear(place) ? " Unknown land near." : "";
            SeatContact[] threats = MovingThreatsTo(place);
            if (threats.Length == 0)
            {
                quietPlaces.Add($"{name}{(land.Length == 0 ? "" : " (unknown land near)")}");
                continue;
            }

            (int ownHitPoints, int ownAttack) = OwnStrengthAt(place);
            string independents = SumText("Independents:", contacts: [.. threats.Where(IsIndependent)], place: place);
            string players = SumText("", contacts: [.. threats.Where(static contact => !IsIndependent(contact))], place: place);
            lines.Add(SeatView.Line($"Danger in {SumDays} days for {name} with HP {ownHitPoints} attack {ownAttack}:{players}{independents}{land}{(IsPressed(place, threats: threats) ? answers.Text(FieldsAt(place), town: town, threats: threats) : "")}"));
        }

        if (quietPlaces.Count != 0)
        {
            lines.Add(SeatView.Line($"No known danger in {SumDays} days for {string.Join(", ", values: quietPlaces)}."));
        }

        return lines;
    }

    /// <summary>The own towns with an army inside where about as much can arrive within two days as stands there, or more.</summary>
    public IReadOnlyList<int> PressedTowns => field ??= [.. GuardedPlaces().Where(entry => entry.Town is not null && IsPressed(entry.Place, threats: MovingThreatsTo(entry.Place))).Select(static entry => entry.Town!.Value)];

    private bool IsPressed(MapCoordinate place, IReadOnlyList<SeatContact> threats) => RatioAt(place, contacts: threats) * StrongerRatio > 1;

    private SeatContact[] MovingThreatsTo(MapCoordinate place) => [.. ThreatsTo(place, isTonight: false).Where(static contact => !IsIndependent(contact) || !contact.StandsStill)];

    /// <summary>Whether the other players have more that can arrive within two days than the seat has there.</summary>
    public bool IsOutnumbered(MapCoordinate place) => RatioAt(place, contacts: [.. ThreatsTo(place, isTonight: false).Where(static contact => !IsIndependent(contact))]) >= StrongerRatio;

    // Most independents guard the place where they stand, so they have a sum of their own.
    public static bool IsIndependent(SeatContact contact) => contact.Player == PlayerId.Independent.Index;

    private string SumText(string start, IReadOnlyList<SeatContact> contacts, MapCoordinate place)
    {
        (int hitPoints, int attack) = SumsOf(contacts);
        return contacts.Count == 0 ? "" : SeatView.Line($" {start}{(start.Length == 0 ? "" : " ")}{NamesOf(contacts)} together HP {hitPoints} attack {attack}, {WordFor(RatioAt(place, contacts: contacts))}.");
    }

    // The leader first, with his town when he is in one.
    private IEnumerable<(string Name, MapCoordinate Place, int? Town)> GuardedPlaces()
    {
        SeatSite[] towns = [.. _scout.Sites.Where(site => site.Kind == SeatSiteKind.Town && site.Owner == _scout.Seat.Index && OwnStrengthAt(site.Place).HitPoints != 0)];
        SeatSite? home = null;
        if (FindLeader(_scout) is { } leader)
        {
            home = towns.FirstOrDefault(town => town.Fields.Contains(leader.Location));
            yield return (home is null ? "your leader" : SeatView.Line($"your leader in S{home.Number}"), leader.Location, home?.Number);
        }

        foreach (SeatSite site in towns.Where(town => town.Number != home?.Number))
        {
            yield return (SeatView.Line($"S{site.Number}"), site.Place, site.Number);
        }
    }

    private static string WordFor(double ratio) => ratio switch
    {
        >= MuchStrongerRatio => "much stronger than you",
        >= StrongerRatio => "stronger than you",
        > 1 / StrongerRatio => "about as strong as you",
        _ => "weaker than you",
    };

    /// <summary>The same for an own army against others, seen from the own army.</summary>
    public static string WordForOwn(double ratio) => ratio switch
    {
        >= MuchStrongerRatio => "much stronger",
        >= StrongerRatio => "stronger",
        > 1 / StrongerRatio => "about as strong",
        > 1 / MuchStrongerRatio => "weaker",
        _ => "much weaker",
    };

    /// <summary>Whether the first strength is not weaker than the other one, in the words of <see cref="WordForOwn"/>.</summary>
    public static bool IsEqualOrStronger(double strength, double other) => strength * StrongerRatio > other;

    /// <summary>One number for the strength of armies together, to compare it with another one.</summary>
    public static double StrengthOf(IReadOnlyList<SeatContact> contacts)
    {
        (int hitPoints, int attack) = SumsOf(contacts);
        return (double)hitPoints * attack;
    }

    // Hit points and attack count both, so the product compares two armies better than one of them.
    private double RatioAt(MapCoordinate place, IReadOnlyList<SeatContact> contacts)
    {
        (int hitPoints, int attack) = SumsOf(contacts);
        (int ownHitPoints, int ownAttack) = OwnStrengthAt(place);
        return (double)hitPoints * attack / Math.Max((double)ownHitPoints * ownAttack, val2: 1);
    }

    private static (int HitPoints, int Attack) SumsOf(IReadOnlyList<SeatContact> contacts)
        => (contacts.Sum(static contact => contact.Units.Sum(static unit => unit.HitPoints)), contacts.Sum(static contact => contact.Units.Sum(static unit => unit.Attack)));

    private (int HitPoints, int Attack) OwnStrengthAt(MapCoordinate place)
    {
        IReadOnlyList<MapCoordinate> fields = FieldsAt(place);
        Troop[] troops = [.. _scout.Player.Armies.Where(army => fields.Contains(army.Location)).SelectMany(static army => army.Units)];
        return (troops.Sum(static troop => troop.GetHitPoints()), troops.Sum(static troop => troop.GetAttack()));
    }

    private IReadOnlyList<MapCoordinate> FieldsAt(MapCoordinate place) => _scout.Sites.FirstOrDefault(site => site.Owner == _scout.Seat.Index && site.Fields.Contains(place))?.Fields ?? [place];

    private SeatContact[] ThreatsTo(MapCoordinate place, bool isTonight)
        => [.. FieldsAt(place).SelectMany(field => _threats.GetValueOrDefault(field) ?? []).Where(threat => threat.IsTonight || !isTonight).Select(static threat => threat.Contact)
            .DistinctBy(static contact => contact.Number).OrderBy(static contact => contact.Number)];

    private string NamesOf(IReadOnlyList<SeatContact> threats)
    {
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

        return string.Join(' ', values: names);
    }

    /// <summary>The same with the count of the fields near by that the seat does not see.</summary>
    public string Text(MapCoordinate place)
    {
        int unseenCount = CountUnseen(place);
        return $"{ReachText(place)}{(unseenCount == 0 ? "" : SeatView.Line($", unseen {unseenCount}"))}";
    }

    private int CountUnseen(MapCoordinate place) => FieldsAround(place).Count(field => !_scout.IsSeen(field));

    private bool HasUnknownLandNear(MapCoordinate place)
    {
        MapCoordinate[] fields = [.. FieldsAround(place)];
        return fields.Count(field => !_scout.GroundAt(field).IsKnown) * UnknownShare >= fields.Length;
    }

    private IEnumerable<MapCoordinate> FieldsAround(MapCoordinate place)
    {
        HexNumberWalkData walk = new(place.X, place.Y, radius: 0);
        while (walk.Radius <= UnseenRadius)
        {
            MapCoordinate field = new(walk.X, Y: walk.Y, MapLevel: place.MapLevel);
            if (_land.IsOnMap(field))
            {
                yield return field;
            }

            walk.Advance();
        }
    }

    /// <param name="IsTonight">Whether the army can be there before the next turn of the seat.</param>
    private readonly record struct Threat(SeatContact Contact, bool IsTonight);
}
