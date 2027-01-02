using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Aow.Game.Session;
using Aow.Game.UI.Dialogs;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Rtl;

namespace Aow.Game.Seats;

/// <summary>
/// What one seat knows at one decision, as text, and the orders that it can give. The text holds what the seat sees
/// and what it remembers of its own sightings, and it says which of the two it is. The view keeps no game object.
/// </summary>
public sealed class SeatView
{
    private const int RequestHashLength = 8;
    private const int LongestDescription = 400;
    private const int LongestArmyList = 16;
    private const int LongestPlaceList = 16;
    private const int LongestBagList = 6;

    /// <summary>The limit of a view in tokens, by <see cref="CountTokens"/>. Lists get shorter for it in the order of <see cref="FitPage"/>, and what always stays can go past it.</summary>
    internal const int LongestView = 9_000;

    /// <summary>A token of the text of a view has about this many bytes. Names, numbers and handles have fewer than plain English.</summary>
    private const int BytesPerToken = 3;

    // How much the own armies tell, the most first. A later one is for a view that is too long with every other list at its shortest.
    private static readonly SeatArmyDetail[] s_details =
    [
        new SeatArmyDetail(ShortensBusyArmies: false, LongestWayList: int.MaxValue, HasSteps: true, HasFactsOfPlayers: true),
        new SeatArmyDetail(ShortensBusyArmies: true, LongestWayList: int.MaxValue, HasSteps: true, HasFactsOfPlayers: true),
        new SeatArmyDetail(ShortensBusyArmies: true, LongestWayList: 2, HasSteps: true, HasFactsOfPlayers: false),
        new SeatArmyDetail(ShortensBusyArmies: true, LongestWayList: 2, HasSteps: false, HasFactsOfPlayers: false),
        new SeatArmyDetail(ShortensBusyArmies: true, LongestWayList: 1, HasSteps: false, HasFactsOfPlayers: false),
        new SeatArmyDetail(ShortensBusyArmies: true, LongestWayList: 0, HasSteps: false, HasFactsOfPlayers: false),
    ];

    private SeatView(string id, int day, IReadOnlyList<string> lines, IReadOnlyList<SeatOffer> offers, SeatNews news)
    {
        Id = id;
        News = news;
        Day = day;
        Lines = lines;
        Offers = offers;
    }

    /// <summary>The number of the play, the number of the decision and a hash of the text. A reply for another position or another game of this run never matches it.</summary>
    public string Id { get; }

    public int Day { get; }

    public IReadOnlyList<string> Lines { get; }

    public IReadOnlyList<SeatOffer> Offers { get; }

    /// <summary>What the line of the news tells and what it has no room for.</summary>
    internal SeatNews News { get; }

    public SeatOffer? FindOffer(string handle) => Offers.FirstOrDefault(offer => offer.Handle == handle);

    /// <summary>Reads the view of the seated player from the newest observation of the scout.</summary>
    /// <param name="lastDay">The day after which the match ends, or null without a limit.</param>
    internal static SeatView Read(SeatScout scout, int play, int decision, int? lastDay = null)
    {
        StrategicMap map = scout.Map;
        Player player = scout.Player;
        SeatNews news = SeatNews.Read(scout);
        List<SeatOffer> dismissals = [];
        string[] head =
        [
            string.Format(CultureInfo.InvariantCulture, format: SeatText.Goal, arg0: SeatDangers.FindLeader(scout) is null ? SeatText.WithoutLeader : SeatText.WithLeader),
            SeatText.ReplyForm,
            SeatText.OrderRules,
            .. GoalLines(map),
            .. lastDay is { } day ? [string.Format(CultureInfo.InvariantCulture, format: SeatText.MatchEnds, arg0: day)] : Array.Empty<string>(),
            Line($"Day {map.Day} gold {player.Gems} income {player.Income} upkeep {player.Upkeep} mana {player.MagicControl.Mana}{SeatTreasury.Read(scout, offers: dismissals)}"),
            .. news.Text is { } newsText ? [newsText] : Array.Empty<string>(),
            .. scout.Notes is { } notes ? [$"{SeatText.NotesTitle}{notes}"] : Array.Empty<string>(),
            .. scout.EndedGoals.Select(static goal => goal.Text),
            SeatText.Legend,
            MapLine(scout),
        ];
        (IReadOnlyList<string> lines, IReadOnlyList<SeatOffer> offers) = FitPage(scout, head: head, headOffers: dismissals);
        string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', values: lines))));
        return new SeatView(Line($"{play}-{decision}-{hash[..RequestHashLength]}"), day: map.Day, lines: lines, offers: offers, news: news);
    }

    /// <summary>About how many tokens a model reads for these lines.</summary>
    internal static int CountTokens(IEnumerable<string> lines) => (lines.Sum(static line => Encoding.UTF8.GetByteCount(line) + 1) + BytesPerToken - 1) / BytesPerToken;

    // Makes the view short enough. The places and the items far from everything of the seat go first, then the foreign
    // armies that are far, and then the lines of own armies that do what they were told and have no news. Their room
    // takes far places again. Questions, proposals, other players, stops, towns and the line of an army without an order always stay.
    // When nothing else is left, the lines of other players keep only the relation and the plain offers, and such an army
    // names fewer of its ways and steps. Its goals stay.
    private static (IReadOnlyList<string> Lines, IReadOnlyList<SeatOffer> Offers) FitPage(SeatScout scout, IReadOnlyList<string> head, IReadOnlyList<SeatOffer> headOffers)
    {
        SeatLand land = new(scout);
        SeatDangers dangers = new(scout, land: land);
        List<string> proposalLines = [], questionLines = [];
        List<SeatOffer> proposalOffers = [], questionOffers = [];
        SeatProposals.Read(scout, lines: proposalLines, offers: proposalOffers);
        SeatHeroes.Read(scout, lines: questionLines, offers: questionOffers);
        questionLines.Add(SeatStudies.Read(scout, offers: questionOffers));
        SeatSpells spells = new(scout, land: land, dangers: dangers);
        spells.Read();
        questionLines.AddRange(spells.Lines);
        questionOffers.AddRange(spells.Offers);
        List<string> lines = [];
        List<SeatOffer> offers = [];
        foreach (SeatArmyDetail detail in s_details)
        {
            dangers.ForgetNames();
            lines = [];
            offers = [];
            lines.AddRange(dangers.SumLines());
            AddTowns(scout, dangers: dangers, lines: lines, offers: offers);
            SeatArmies armies = new(scout, land: land, dangers: dangers, detail: detail);
            armies.Read();
            SeatTailList places = PlaceLines(scout, named: new SortedSet<int>(armies.NamedSites.Concat(spells.NamedSites)));
            SeatTailList bags = BagLines(scout, named: armies.NamedBags);
            SeatTailList contacts = ArmyLines(scout, dangers: dangers, named: new SortedSet<int>(armies.NamedContacts.Concat(dangers.NamedContacts).Concat(spells.NamedContacts)));
            List<string> playerLines = [];
            List<SeatOffer> playerOffers = [];
            SeatDiplomacy.Read(scout, hasFacts: detail.HasFactsOfPlayers, lines: playerLines, offers: playerOffers);
            string[] firstLines = [.. head, .. lines, .. proposalLines, .. playerLines, .. questionLines];
            string[] lastLines =
            [
                .. armies.Lines,
                $"{SeatSurrenderOffer.SurrenderHandle} {SeatText.SurrenderNote}",
                $"{SeatEndOffer.EndHandle} {SeatText.EndDescription}",
            ];
            offers = [.. headOffers, .. offers, .. proposalOffers, .. playerOffers, .. questionOffers, .. armies.Offers, new SeatSurrenderOffer(), new SeatEndOffer(scout.Map.Day)];
            int spareCount = LongestView - CountTokens(firstLines.Concat(lastLines));
            foreach (SeatTailList list in new[] { places, bags, contacts })
            {
                while (CountTokens([.. contacts.Lines, .. places.Lines, .. bags.Lines]) > spareCount && list.Shorten())
                {
                }
            }

            string[] middleLines = [.. contacts.Lines, .. places.Lines, .. bags.Lines];
            lines = [.. firstLines, .. middleLines, .. lastLines];
            if (CountTokens(lines) <= LongestView)
            {
                break;
            }
        }

        return (lines, offers);
    }

    internal static string Line(FormattableString text) => FormattableString.Invariant(text);

    internal static string PlaceText(MapCoordinate place) => Line($"{place.X},{place.Y},{place.MapLevel}");

    // Whether the seat sees it now, or the day of its last look.
    private static string SightingText(bool isSeen, int? seenDay, bool hasLeft)
        => isSeen ? "seen now" : seenDay is not { } day ? "only on the explored map" : Line($"{(hasLeft ? "went away, " : "")}last seen day {day}");

    // The words of the scenario window that the player opens, with the amount that the window leaves out.
    private static IEnumerable<string> GoalLines(StrategicMap map)
    {
        string amount = map.VictoryCondition switch
        {
            StrategicMapVictoryCondition.AccumulateGold => Line($" {map.VictoryGold}"),
            StrategicMapVictoryCondition.AccumulateMana => Line($" {map.VictoryMana}"),
            StrategicMapVictoryCondition.None or StrategicMapVictoryCondition.CaptureLocations or _ => "",
        };
        string[] goals = [.. PopupWindows.GoalLines(map)];
        yield return $"Scenario {map.MapName}. {goals[0]}{amount}. {string.Join(". ", values: goals[1..])}.";
        string description = string.Join(' ', values: Enumerable.Range(0, count: map.Description.Count).Select(index => DelphiStrings.Trim(map.Description[index])).Where(static line => line.Length != 0));
        if (description.Length != 0)
        {
            yield return description.Length <= LongestDescription ? description : $"{description[..LongestDescription]}...";
        }
    }

    private static string MapLine(SeatScout scout)
    {
        MapContainer container = scout.Map.MapContainer;
        int seenCount = 0, exploredCount = 0, fieldCount = 0;
        for (int level = 0; level < container.LevelCount; level++)
        {
            foreach (MapField field in container[level].Fields)
            {
                seenCount += scout.IsSeen(field) ? 1 : 0;
            }

            foreach (SeatGround ground in scout.GroundOf(level))
            {
                fieldCount++;
                exploredCount += ground.IsKnown ? 1 : 0;
            }
        }

        return Line($"Map {container.Width}x{container.Height}x{container.LevelCount} seen now {seenCount} explored {exploredCount} of {fieldCount} cells including borders.");
    }

    private static void AddTowns(SeatScout scout, SeatDangers dangers, List<string> lines, List<SeatOffer> offers)
    {
        Player player = scout.Player;
        List<string> otherSites = [];
        for (int i = 0; i < player.Structures.Count; i++)
        {
            // The seat sees every field around its own sites, so the record has them.
            PlayerStructure structure = player.Structures[i];
            MapCoordinate place = new(structure.HexX, Y: structure.HexY, MapLevel: structure.HexLevel);
            int number = scout.FindSite(place)!.Number;
            if (structure is not City city)
            {
                otherSites.Add(Line($"P{number} {structure.GetName()} {PlaceText(place)}{(structure.IsRazed ? ", razed" : "")}{dangers.ReachText(place)}"));
                continue;
            }

            string subject = Line($"S{number}");
            ProductionControl production = city.Production;
            List<string> builds = [];
            for (int slot = 0; production.Queue.Count == 0 && slot < production.UnitProductions.Count; slot++)
            {
                if (!SeatBuildOffer.CanBuild(city, slot: slot).IsAllowed)
                {
                    continue;
                }

                int unitIndex = production.UnitProductions[slot].UnitIndex;
                string unitName = player.Engine.GamePack.UnitResources[unitIndex].GetUnitName();
                string handle = Line($"{subject}.{slot}");
                builds.Add(Line($"{handle} {unitName} {production.UnitProductionGold(slot)}/{production.UnitProductionGoldUpkeep(slot)}/{production.UnitProductionTime(slot)}"));
                offers.Add(new SeatBuildOffer(
                    handle,
                    subject: subject,
                    city: place,
                    cityName: city.GetName(),
                    slot: slot,
                    unitIndex: unitIndex,
                    unitName: unitName));
            }

            string garrison = SeatUnits.FindArmy(scout.Map, location: place) is null ? ", no army inside" : "";
            string offered = builds.Count == 0 ? IdleText(city) : $": {string.Join("; ", values: builds)}";
            lines.Add(Line($"{subject} City {city.GetName()} {PlaceText(place)} {production.Status} {city.ActiveAction} queued {production.Queue.Count}{(city.IsRazed ? ", razed" : "")}{garrison}{dangers.Text(place)}{offered}"));
        }

        // A town whose list of units is empty says why, so that nobody takes it for a town that works.
        string IdleText(City city)
        {
            ProductionControl production = city.Production;
            int[] prices = [.. Enumerable.Range(0, count: production.Queue.Count == 0 ? production.UnitProductions.Count : 0).Where(slot => production.UnitProductions[slot].Researched).Select(production.UnitProductionGold)];
            return prices.Length != 0 && prices.Min() is var price && price > player.Gems ? Line($", stands idle, its cheapest unit costs {price} gold") : "";
        }

        if (otherSites.Count != 0)
        {
            lines.Add($"Your other sites: {string.Join("; ", values: otherSites)}");
        }
    }

    // What an offer names comes first, then the nearest ones.
    private static SeatTailList ArmyLines(SeatScout scout, SeatDangers dangers, IReadOnlySet<int> named)
    {
        SeatContact[] contacts = [.. scout.Contacts.OrderByDescending(contact => named.Contains(contact.Number))
            .ThenBy(static contact => contact.HasLeft)
            .ThenBy(contact => NearestDistance(scout, place: contact.Place))
            .ThenBy(static contact => contact.Number)];
        return new SeatTailList(
            [.. contacts.Take(Math.Max(named.Count, val2: LongestArmyList)).Select(contact => ContactLine(scout, contact: contact, newer: dangers.FindNewerSighting(contact)))],
            neededCount: named.Count,
            totalCount: contacts.Length,
            rest: "more foreign armies further away");
    }

    private static string ContactLine(SeatScout scout, SeatContact contact, int? newer)
    {
        string sighting = SightingText(contact.IsSeen, seenDay: contact.SeenDay, hasLeft: contact.HasLeft);
        return Line($"E{contact.Number} {OwnerText(scout, owner: contact.Player)} {PlaceText(contact.Place)} {sighting}{TalkText(contact.WouldTalk, isSeen: contact.IsSeen, terms: scout.FindTerms(contact))}{(newer is { } number ? Line($", perhaps the same army as E{number}") : "")}: {UnitsText(contact)}");
    }

    private static string TalkText(bool wouldTalk, bool isSeen, SeatTerms? terms)
        => !wouldTalk ? "" : terms is { Gold: var gold } ? Line($", ready to talk for {gold} gold") : isSeen ? ", refused to talk today" : ", ready to talk then";

    private static string UnitsText(SeatContact contact)
    {
        IEnumerable<string> units = contact.Units.GroupBy(static unit => (unit.Name, unit.HitPoints))
            .Select(static group => Line($"{(group.Count() == 1 ? "" : Line($"{group.Count()} "))}{group.Key.Name}/{group.Key.HitPoints}"));
        return Line($"{string.Join(", ", values: units)}. HP {contact.Units.Sum(static unit => unit.HitPoints)} attack {contact.Units.Sum(static unit => unit.Attack)} defense {contact.Units.Sum(static unit => unit.Defense)}");
    }

    private static SeatTailList PlaceLines(SeatScout scout, IReadOnlySet<int> named)
    {
        SeatSite[] sites = [.. scout.Sites.Where(site => SeatArmies.IsInteresting(scout, site: site) || site.IsVictorySite || named.Contains(site.Number))
            .Where(site => site.Owner != scout.Seat.Index || site.IsVictorySite)
            .OrderByDescending(site => named.Contains(site.Number) || site.IsVictorySite)
            .ThenBy(static site => site.Kind != SeatSiteKind.Town)
            .ThenBy(site => NearestDistance(scout, place: site.Place))
            .ThenBy(static site => site.Number)];
        int neededCount = sites.Count(site => named.Contains(site.Number) || site.IsVictorySite);
        return new SeatTailList(
            [.. sites.Take(Math.Max(neededCount, val2: LongestPlaceList)).Select(site => PlaceLine(scout, site: site))],
            neededCount: neededCount,
            totalCount: sites.Length,
            rest: "more places further away");
    }

    private static string PlaceLine(SeatScout scout, SeatSite site)
    {
        string marks = string.Concat(
            site is { HasWalls: true, IsGuarded: true } && site.Owner != scout.Seat.Index ? ", walls" : "",
            TalkText(site.WouldTalk, isSeen: site.IsSeen, terms: scout.FindTerms(site)),
            site.IsRazed ? ", razed" : "",
            site.IsSearched ? ", searched" : "");
        return Line($"P{site.Number} {(site.Kind == SeatSiteKind.Town && site.SeenDay is not null ? "Town " : "")}{site.Name} {PlaceText(site.Place)} {StateText(scout, site: site)}{marks}{(site.IsVictorySite ? ", you need it to win" : "")}");
    }

    private static SeatTailList BagLines(SeatScout scout, IReadOnlySet<int> named)
    {
        SeatBag[] bags = [.. scout.Bags.OrderByDescending(bag => named.Contains(bag.Number)).ThenBy(bag => NearestDistance(scout, place: bag.Place)).ThenBy(static bag => bag.Number)];
        return new SeatTailList(
            [.. bags.Take(Math.Max(named.Count, val2: LongestBagList)).Select(static bag => Line($"I{bag.Number} {PlaceText(bag.Place)} {SightingText(bag.IsSeen, seenDay: bag.SeenDay, hasLeft: false)}: {(bag.Items is { } items ? string.Join(", ", values: items.Select(static item => item.Name)) : SeatText.UnknownItems)}"))],
            neededCount: named.Count,
            totalCount: bags.Length,
            rest: "more places with items further away");
    }

    // Who owns a site and who is in it, as far as the seat knows.
    private static string StateText(SeatScout scout, SeatSite site)
    {
        if (site.Owner == scout.Seat.Index)
        {
            return "yours";
        }

        string owner = site.LostDay is { } day ? Line($"you lost it on day {day}, owner unknown") : site.SeenDay is null ? "owner unknown" : site.Owner is { } known ? OwnerText(scout, owner: known) : "without an owner";
        string army = !SeatLand.IsClosed(site, seat: scout.Seat.Index)
            ? ""
            : scout.FindGarrison(site) is { } garrison
            ? Line($", E{garrison.Number} inside{(garrison.IsSeen ? "" : Line($" on day {garrison.SeenDay}"))}")
            : scout.SeesEmpty(site) ? ", no army seen inside" : ", army unknown";
        return $"{owner}, {SightingText(site.IsSeen, seenDay: site.SeenDay, hasLeft: false)}{army}";
    }

    private static string OwnerText(SeatScout scout, int owner)
        => scout.RelationTo(owner) is { } relation ? $"{scout.NameOf(owner)} ({SeatText.RelationName(relation)})" : scout.NameOf(owner);

    private static int NearestDistance(SeatScout scout, MapCoordinate place)
        => scout.Player.Armies.Select(static army => army.Location)
            .Concat(scout.Player.Structures.Select(static structure => new MapCoordinate(structure.HexX, Y: structure.HexY, MapLevel: structure.HexLevel)))
            .Select(own => SeatScout.Distance(own, second: place))
            .DefaultIfEmpty(int.MaxValue)
            .Min();
}

/// <summary>A list of a view whose last lines are the ones that matter least. What is not in it, its last line counts.</summary>
/// <param name="lines">The lines that the list has with enough room.</param>
/// <param name="neededCount">How many lines stay in any case, because something else in the view names them.</param>
/// <param name="totalCount">How many lines the whole list has.</param>
/// <param name="rest">What the lines that are left out are.</param>
internal sealed class SeatTailList(IReadOnlyList<string> lines, int neededCount, int totalCount, string rest)
{
    private int _shownCount = lines.Count;

    public IEnumerable<string> Lines => _shownCount == totalCount ? lines : lines.Take(_shownCount).Append(SeatView.Line($"And {totalCount - _shownCount} {rest}."));

    /// <summary>Leaves out one more line.</summary>
    /// <returns>False when the others have to stay.</returns>
    public bool Shorten()
    {
        if (_shownCount <= neededCount)
        {
            return false;
        }

        _shownCount--;
        return true;
    }
}
