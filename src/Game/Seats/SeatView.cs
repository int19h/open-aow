using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Aow.Game.Session;
using Aow.Game.UI.Dialogs;
using Aow.Game.World.Map;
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
    private const int LongestBagList = 6;

    /// <summary>The limit of a view in tokens, by <see cref="CountTokens"/>. Lists get shorter for it in the order of <see cref="FitPage"/>, and what always stays can go past it.</summary>
    internal const int LongestView = 9_000;

    /// <summary>A token of the text of a view has about this many bytes. Names, numbers and handles have fewer than plain English.</summary>
    private const int BytesPerToken = 3;

    // How much the own armies tell, the most first. A later one is for a view that is too long with every other list at its shortest.
    private static readonly SeatArmyDetail[] s_details =
    [
        new SeatArmyDetail(ShortensBusyArmies: false, LongestWayList: int.MaxValue, HasSteps: true, HasFactsOfPlayers: true, HasFactsOfPlaces: true, HasRareWorks: true, SharesBuildLists: false),
        new SeatArmyDetail(ShortensBusyArmies: true, LongestWayList: int.MaxValue, HasSteps: true, HasFactsOfPlayers: true, HasFactsOfPlaces: true, HasRareWorks: true, SharesBuildLists: true),
        new SeatArmyDetail(ShortensBusyArmies: true, LongestWayList: 2, HasSteps: true, HasFactsOfPlayers: false, HasFactsOfPlaces: true, HasRareWorks: false, SharesBuildLists: true),
        new SeatArmyDetail(ShortensBusyArmies: true, LongestWayList: 2, HasSteps: false, HasFactsOfPlayers: false, HasFactsOfPlaces: true, HasRareWorks: false, SharesBuildLists: true),
        new SeatArmyDetail(ShortensBusyArmies: true, LongestWayList: 1, HasSteps: false, HasFactsOfPlayers: false, HasFactsOfPlaces: true, HasRareWorks: false, SharesBuildLists: true),
        new SeatArmyDetail(ShortensBusyArmies: true, LongestWayList: 0, HasSteps: false, HasFactsOfPlayers: false, HasFactsOfPlaces: true, HasRareWorks: false, SharesBuildLists: true),
        new SeatArmyDetail(ShortensBusyArmies: true, LongestWayList: 0, HasSteps: false, HasFactsOfPlayers: false, HasFactsOfPlaces: false, HasRareWorks: false, SharesBuildLists: true),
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
    // names fewer of its ways and steps. Its goals stay. At last the places keep only their owner and what they pay.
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
        SeatPlaces knownPlaces = new(scout, land: land);
        SeatTowns ownTowns = new(scout, places: knownPlaces);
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
            ownTowns.Read(dangers, detail: detail, lines: lines, offers: offers);
            SeatArmies armies = new(scout, land: land, dangers: dangers, detail: detail);
            armies.Read();
            SortedSet<int> namedSites = [.. armies.NamedSites, .. spells.NamedSites];
            SeatTailList towns = knownPlaces.ReadTowns(namedSites, hasFacts: detail.HasFactsOfPlaces);
            SeatTailList places = knownPlaces.ReadOthers(namedSites, hasFacts: detail.HasFactsOfPlaces);
            SeatTailList bags = BagLines(scout, named: armies.NamedBags);
            SeatTailList contacts = ArmyLines(scout, dangers: dangers, named: new SortedSet<int>(armies.NamedContacts.Concat(dangers.NamedContacts).Concat(spells.NamedContacts)));
            List<string> playerLines = [];
            List<SeatOffer> playerOffers = [];
            SeatDiplomacy.Read(scout, hasFacts: detail.HasFactsOfPlayers, lines: playerLines, offers: playerOffers);
            string[] firstLines = [.. head, .. lines, .. proposalLines, .. playerLines, .. questionLines];
            string[] lastLines =
            [
                .. armies.Lines,
                .. armies.Lines.Concat(spells.Lines).Any(static line => line.Contains(SeatText.MagicIceWord)) ? [SeatText.IceLegend] : Array.Empty<string>(),
                .. SeatNeeds.Read([.. offers, .. proposalOffers, .. questionOffers, .. armies.Offers], readyCasts: spells.ReadyCasts, idleArmies: armies.IdleArmies) is { } needs ? [needs] : Array.Empty<string>(),
                $"{SeatSurrenderOffer.SurrenderHandle} {SeatText.SurrenderNote}",
                $"{SeatEndOffer.EndHandle} {SeatText.EndDescription}",
            ];
            offers = [.. headOffers, .. offers, .. proposalOffers, .. playerOffers, .. questionOffers, .. armies.Offers, new SeatSurrenderOffer(), new SeatEndOffer(scout.Map.Day)];
            int spareCount = LongestView - CountTokens(firstLines.Concat(lastLines));
            foreach (SeatTailList list in new[] { places, bags, towns, contacts })
            {
                while (CountTokens([.. contacts.Lines, .. towns.Lines, .. places.Lines, .. bags.Lines]) > spareCount && list.Shorten())
                {
                }
            }

            string[] middleLines = [.. contacts.Lines, .. towns.Lines, .. places.Lines, .. bags.Lines];
            offers = [.. offers.Concat(towns.Offers).DistinctBy(static offer => offer.Handle)];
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
    internal static string SightingText(bool isSeen, int? seenDay, bool hasLeft)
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

    // What an offer names comes first, then the nearest ones.
    private static SeatTailList ArmyLines(SeatScout scout, SeatDangers dangers, IReadOnlySet<int> named)
    {
        SeatContact[] contacts = [.. scout.Contacts.OrderByDescending(contact => named.Contains(contact.Number))
            .ThenBy(static contact => contact.HasLeft)
            .ThenBy(contact => SeatPlaces.NearestDistance(scout, place: contact.Place))
            .ThenBy(static contact => contact.Number)];
        return new SeatTailList(
            contacts.Take(Math.Max(named.Count, val2: LongestArmyList)).Select(contact => new SeatListLine(ContactLine(scout, contact: contact, newer: dangers.FindNewerSighting(contact)), isNeeded: named.Contains(contact.Number), offers: [])),
            totalCount: contacts.Length,
            rest: "more foreign armies further away");
    }

    private static string ContactLine(SeatScout scout, SeatContact contact, int? newer)
    {
        string sighting = SightingText(contact.IsSeen, seenDay: contact.SeenDay, hasLeft: contact.HasLeft);
        return Line($"E{contact.Number} {OwnerText(scout, owner: contact.Player)} {PlaceText(contact.Place)}{IceText(scout, place: contact.Place)} {sighting}{TalkText(contact.WouldTalk, isSeen: contact.IsSeen, terms: scout.FindTerms(contact))}{(newer is { } number ? Line($", perhaps the same army as E{number}") : "")}: {UnitsText(contact)}");
    }

    // A player sees the glitter of magic ice and not its days. Only the maker knows when it is sure.
    private static string IceText(SeatScout scout, MapCoordinate place)
        => scout.GroundAt(place) is not { IsIce: true } ground ? "" : !ground.IsMagicIce ? $" {SeatText.NaturalIce}," : $" {SeatText.MagicIce}{(scout.FindIceMeltDay(place) is null ? "" : SeatIceRules.MeltText(scout, place: place))},";

    internal static string TalkText(bool wouldTalk, bool isSeen, SeatTerms? terms)
        => !wouldTalk ? "" : terms is { Gold: var gold } ? Line($", ready to talk for {gold} gold") : isSeen ? ", refused to talk today" : ", ready to talk then";

    private static string UnitsText(SeatContact contact)
    {
        IEnumerable<string> units = contact.Units.GroupBy(static unit => (unit.Name, unit.HitPoints))
            .Select(static group => Line($"{(group.Count() == 1 ? "" : Line($"{group.Count()} "))}{group.Key.Name}/{group.Key.HitPoints}"));
        return Line($"{string.Join(", ", values: units)}. HP {contact.Units.Sum(static unit => unit.HitPoints)} attack {contact.Units.Sum(static unit => unit.Attack)} defense {contact.Units.Sum(static unit => unit.Defense)}");
    }

    private static SeatTailList BagLines(SeatScout scout, IReadOnlySet<int> named)
    {
        SeatBag[] bags = [.. scout.Bags.OrderByDescending(bag => named.Contains(bag.Number)).ThenBy(bag => SeatPlaces.NearestDistance(scout, place: bag.Place)).ThenBy(static bag => bag.Number)];
        return new SeatTailList(
            bags.Take(Math.Max(named.Count, val2: LongestBagList)).Select(bag => new SeatListLine(Line($"I{bag.Number} {PlaceText(bag.Place)} {SightingText(bag.IsSeen, seenDay: bag.SeenDay, hasLeft: false)}: {(bag.Items is { } items ? string.Join(", ", values: items.Select(static item => item.Name)) : SeatText.UnknownItems)}"), isNeeded: named.Contains(bag.Number), offers: [])),
            totalCount: bags.Length,
            rest: "more places with items further away");
    }

    internal static string OwnerText(SeatScout scout, int owner)
        => scout.RelationTo(owner) is { } relation ? $"{scout.NameOf(owner)} ({SeatText.RelationName(relation)})" : scout.NameOf(owner);
}

/// <summary>One line of a list of a view.</summary>
/// <param name="isNeeded">Whether the line stays in any case, because something else in the view names it.</param>
/// <param name="offers">The orders that only this line names. They are there as long as it is.</param>
/// <param name="count">How many entries of the list the line has.</param>
internal sealed class SeatListLine(string text, bool isNeeded, IReadOnlyList<SeatOffer> offers, int count = 1)
{
    public string Text => text;

    public bool IsNeeded => isNeeded;

    public IReadOnlyList<SeatOffer> Offers => offers;

    public int Count => count;
}

/// <summary>A list of a view whose last lines are the ones that matter least. What is not in it, its last line counts.</summary>
/// <param name="lines">The lines that the list has with enough room.</param>
/// <param name="totalCount">How many entries the whole list has.</param>
/// <param name="rest">What the entries that are left out are.</param>
internal sealed class SeatTailList(IEnumerable<SeatListLine> lines, int totalCount, string rest)
{
    private readonly List<SeatListLine> _lines = [.. lines];

    public IEnumerable<string> Lines
    {
        get
        {
            int restCount = totalCount - _lines.Sum(static line => line.Count);
            IEnumerable<string> texts = _lines.Select(static line => line.Text);
            return restCount == 0 ? texts : texts.Append(SeatView.Line($"And {restCount} {rest}."));
        }
    }

    public IEnumerable<SeatOffer> Offers => _lines.SelectMany(static line => line.Offers);

    /// <summary>Leaves out one more line.</summary>
    /// <returns>False when the others have to stay.</returns>
    public bool Shorten()
    {
        int last = _lines.FindLastIndex(static line => !line.IsNeeded);
        if (last < 0)
        {
            return false;
        }

        _lines.RemoveAt(last);
        return true;
    }
}
