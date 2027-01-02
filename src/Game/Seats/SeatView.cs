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
    internal const int LongestView = 8_500;

    /// <summary>A token of the text of a view has about this many bytes. Names, numbers and handles have fewer than plain English.</summary>
    private const int BytesPerToken = 3;

    // What a view leaves out when it is too long, one thing after the other. The first ones matter least for the decision of
    // this turn. The own armies and towns, the threats, the towns in reach and the ice stay longest.
    private static readonly SeatViewDetail[] s_details = [.. DetailsInOrder()];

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
        (IReadOnlyList<string> lines, IReadOnlyList<SeatOffer> offers) = FitPage(scout, head: head, story: StoryOf(map), headOffers: dismissals);
        string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', values: lines))));
        return new SeatView(Line($"{play}-{decision}-{hash[..RequestHashLength]}"), day: map.Day, lines: lines, offers: offers, news: news);
    }

    /// <summary>About how many tokens a model reads for these lines.</summary>
    internal static int CountTokens(IEnumerable<string> lines) => (lines.Sum(static line => Encoding.UTF8.GetByteCount(line) + 1) + BytesPerToken - 1) / BytesPerToken;

    private static IEnumerable<SeatViewDetail> DetailsInOrder()
    {
        SeatViewDetail detail = new(new SeatArmyDetail(ShortensBusyArmies: false, LongestWayList: int.MaxValue, HasSteps: true), LastUse: SeatUse.None, HasRareWorks: true, HasInstallations: true, HasStory: true, SharesBuildLists: false, HasFactsOfPlayers: true, HasFactsOfPlaces: true);
        yield return detail;

        // A town that builds the same as an earlier one loses nothing with a shorter list. Then the lists that no army reaches.
        yield return detail = detail with { SharesBuildLists = true, LastUse = SeatUse.FarArmy };
        yield return detail = detail with { HasRareWorks = false };
        yield return detail = detail with { LastUse = SeatUse.FarTown };
        yield return detail = detail with { Armies = detail.Armies with { HasSteps = false } };

        // The story of the map, armies that do what they were told, the third way of an army, and the places that only pay.
        yield return detail = detail with { HasStory = false };
        yield return detail = detail with { Armies = detail.Armies with { ShortensBusyArmies = true } };
        yield return detail = detail with { Armies = detail.Armies with { LongestWayList = 2 } };
        yield return detail = detail with { LastUse = SeatUse.Place };
        yield return detail = detail with { HasFactsOfPlayers = false };
        yield return detail = detail with { Armies = detail.Armies with { LongestWayList = 1 } };
        yield return detail = detail with { HasFactsOfPlaces = false };
        yield return detail = detail with { Armies = detail.Armies with { LongestWayList = 0 } };
        yield return detail = detail with { LastUse = SeatUse.NearArmy };
        yield return detail with { HasInstallations = false };
    }

    // Makes the view short enough by one ranking across all of its parts. Questions, proposals, other players, stops, towns,
    // the line of an army without an order, its goals, and everything that another line names always stay.
    private static (IReadOnlyList<string> Lines, IReadOnlyList<SeatOffer> Offers) FitPage(SeatScout scout, IReadOnlyList<string> head, string? story, IReadOnlyList<SeatOffer> headOffers)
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
        SeatArmyDetail? readDetail = null;
        SeatArmies? armies = null;
        foreach (SeatViewDetail detail in s_details)
        {
            // The armies are the dearest part, so a step that changes nothing of them takes them as they are.
            if (armies is null || readDetail != detail.Armies)
            {
                dangers.ForgetNames();
                armies = new SeatArmies(scout, land: land, dangers: dangers, detail: detail.Armies);
                armies.Read();
                readDetail = detail.Armies;
            }

            SeatAnswers answers = new(scout, towns: ownTowns, spells: spells, armies: armies, longestList: detail.Armies.LongestWayList);
            lines = [.. dangers.SumLines(answers)];
            offers = [.. answers.Offers];
            SortedSet<int> namedSites = [.. armies.NamedSites, .. spells.NamedSites];
            ownTowns.Read(dangers, named: namedSites, hasPoorSites: detail.LastUse < SeatUse.PoorPlace, hasRareWorks: detail.HasRareWorks, hasInstallations: detail.HasInstallations, sharesBuildLists: detail.SharesBuildLists, lines: lines, offers: offers);
            SeatTailList towns = knownPlaces.ReadTowns(namedSites, hasFacts: detail.HasFactsOfPlaces);
            SeatTailList places = knownPlaces.ReadOthers(namedSites, hasFacts: detail.HasFactsOfPlaces);
            SeatTailList bags = BagLines(scout, named: armies.NamedBags);
            SeatTailList contacts = ArmyLines(scout, dangers: dangers, named: new SortedSet<int>(armies.NamedContacts.Concat(dangers.NamedContacts).Concat(spells.NamedContacts)));
            List<string> playerLines = [];
            List<SeatOffer> playerOffers = [];
            SeatDiplomacy.Read(scout, hasFacts: detail.HasFactsOfPlayers, lines: playerLines, offers: playerOffers);
            string[] firstLines = [.. detail.HasStory ? head : head.Where(line => line != story), .. lines, .. proposalLines, .. playerLines, .. questionLines];
            string[] lastLines =
            [
                .. armies.Lines,
                .. armies.Lines.Concat(spells.Lines).Any(static line => line.Contains(SeatText.MagicIceWord)) ? [SeatText.IceLegend] : Array.Empty<string>(),
                .. SeatNeeds.Read([.. proposalOffers, .. questionOffers, .. armies.Offers], readyCasts: spells.ReadyCasts, idlePlaces: ownTowns.IdlePlaces, idleArmies: armies.IdleArmies) is { } needs ? [needs] : Array.Empty<string>(),
                $"{SeatSurrenderOffer.SurrenderHandle} {SeatText.SurrenderNote}",
                $"{SeatEndOffer.EndHandle} {SeatText.EndDescription}{SeatNeeds.EndText(armies.MovableArmies, idleCount: armies.IdleArmies.Count)}",
            ];
            offers = [.. headOffers, .. offers, .. proposalOffers, .. playerOffers, .. questionOffers, .. armies.Offers, new SeatSurrenderOffer(), new SeatEndOffer(scout.Map.Day)];
            int spareCount = LongestView - CountTokens(firstLines.Concat(lastLines));
            SeatTailList[] lists = [contacts, towns, places, bags];
            while (CountTokens(lists.SelectMany(static list => list.Lines)) > spareCount && lists.MinBy(static list => list.LeastUse ?? SeatUse.Needed) is { LeastUse: { } use } list && use <= detail.LastUse)
            {
                list.Shorten();
            }

            offers = [.. offers.Concat(towns.Offers).DistinctBy(static offer => offer.Handle)];
            lines = [.. firstLines, .. lists.SelectMany(static list => list.Lines), .. lastLines];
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
        if (StoryOf(map) is { } story)
        {
            yield return story;
        }
    }

    private static string? StoryOf(StrategicMap map)
    {
        string description = string.Join(' ', values: Enumerable.Range(0, count: map.Description.Count).Select(index => DelphiStrings.Trim(map.Description[index])).Where(static line => line.Length != 0));
        return description.Length == 0 ? null : description.Length <= LongestDescription ? description : $"{description[..LongestDescription]}...";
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

    // What an offer names comes first, then the ones that can be here soon, then the nearest ones.
    private static SeatTailList ArmyLines(SeatScout scout, SeatDangers dangers, IReadOnlySet<int> named)
    {
        SeatContact[] contacts = [.. scout.Contacts.OrderByDescending(contact => named.Contains(contact.Number))
            .ThenByDescending(dangers.IsNear)
            .ThenBy(static contact => contact.HasLeft)
            .ThenBy(contact => SeatPlaces.NearestDistance(scout, place: contact.Place))
            .ThenBy(static contact => contact.Number)];
        return new SeatTailList(
            contacts.Take(Math.Max(named.Count, val2: LongestArmyList)).Select(contact => new SeatListLine(ContactLine(scout, contact: contact, newer: dangers.FindNewerSighting(contact)), isNeeded: named.Contains(contact.Number), use: dangers.IsNear(contact) ? SeatUse.NearArmy : SeatUse.FarArmy, offers: [])),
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
            bags.Take(Math.Max(named.Count, val2: LongestBagList)).Select(bag => new SeatListLine(Line($"I{bag.Number} {PlaceText(bag.Place)} {SightingText(bag.IsSeen, seenDay: bag.SeenDay, hasLeft: false)}: {(bag.Items is { } items ? string.Join(", ", values: items.Select(static item => item.Name)) : SeatText.UnknownItems)}"), isNeeded: named.Contains(bag.Number), use: SeatUse.Items, offers: [])),
            totalCount: bags.Length,
            rest: "more places with items further away");
    }

    internal static string OwnerText(SeatScout scout, int owner)
        => scout.RelationTo(owner) is { } relation ? $"{scout.NameOf(owner)} ({SeatText.RelationName(relation)})" : scout.NameOf(owner);
}

/// <summary>What a line of a list is good for in the decision of this turn, the least first.</summary>
internal enum SeatUse
{
    None,
    Items,

    /// <summary>A place that pays nothing.</summary>
    PoorPlace,

    /// <summary>A foreign army that cannot be at anything of the seat within three days.</summary>
    FarArmy,

    /// <summary>A town that no army of the seat reaches.</summary>
    FarTown,

    /// <summary>A place that pays something, or whose pay nobody knows.</summary>
    Place,

    /// <summary>A town in reach with guards that are stronger than each army of the seat.</summary>
    StrongTown,

    /// <summary>A town in reach that an army of the seat can win.</summary>
    OpenTown,
    NearArmy,

    /// <summary>Something else in the view names it.</summary>
    Needed,
}

/// <summary>How much a view tells.</summary>
/// <param name="LastUse">The lines up to this use go out when there is no room for them.</param>
/// <param name="HasRareWorks">Whether the towns offer the works that they seldom need.</param>
/// <param name="HasInstallations">Whether the towns offer to install a unit. A seat with very many towns builds the units that they have.</param>
/// <param name="HasStory">Whether the text about the map is in it.</param>
/// <param name="SharesBuildLists">Whether a town that builds the same units as an earlier one names that one instead of the units.</param>
/// <param name="HasFactsOfPlayers">Whether the line of another player has more than the relation and the plain offers.</param>
/// <param name="HasFactsOfPlaces">Whether the line of a place says when the seat saw it and who is inside.</param>
internal readonly record struct SeatViewDetail(SeatArmyDetail Armies, SeatUse LastUse, bool HasRareWorks, bool HasInstallations, bool HasStory, bool SharesBuildLists, bool HasFactsOfPlayers, bool HasFactsOfPlaces);

/// <summary>One line of a list of a view.</summary>
/// <param name="isNeeded">Whether the line stays in any case, because something else in the view names it.</param>
/// <param name="use">What it is good for when nothing names it.</param>
/// <param name="offers">The orders that only this line names. They are there as long as it is.</param>
/// <param name="count">How many entries of the list the line has.</param>
internal sealed class SeatListLine(string text, bool isNeeded, SeatUse use, IReadOnlyList<SeatOffer> offers, int count = 1)
{
    public string Text => text;

    public SeatUse Use => isNeeded ? SeatUse.Needed : use;

    public IReadOnlyList<SeatOffer> Offers => offers;

    public int Count => count;
}

/// <summary>A list of a view. Of the lines with the same use the last ones matter least. What is not in it, its last line counts.</summary>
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

    /// <summary>The use of the line that goes out next, or null when all of them have to stay.</summary>
    public SeatUse? LeastUse => _lines.Where(static line => line.Use != SeatUse.Needed).Min(static line => (SeatUse?)line.Use);

    /// <summary>Leaves out the line with the least use.</summary>
    public void Shorten() => _lines.RemoveAt(_lines.FindLastIndex(line => line.Use == LeastUse));
}
