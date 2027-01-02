using Aow.Game.World.Map;
using Aow.Game.World.Structures;

namespace Aow.Game.Seats;

/// <summary>
/// The part of a view about the places that the seat knows: the towns to take with the armies for them, the other places
/// with what each one pays, and the ones that pay nothing.
/// </summary>
internal sealed class SeatPlaces
{
    private const int LongestTownList = 16;

    /// <summary>So many places have their owner, their last sighting and who is inside. The others only say what they pay.</summary>
    private const int LongestPlaceList = 16, LongestShortList = 40, LongestPoorList = 12;

    private readonly SeatScout _scout;
    private readonly SeatTownReach _reach;
    private readonly Dictionary<int, SeatPay> _pays = [];

    public SeatPlaces(SeatScout scout, SeatLand land)
    {
        _scout = scout;
        _reach = new SeatTownReach(scout, land: land);
        Dictionary<MapCoordinate, PlayerStructure> own = scout.Player.Structures.ToDictionary(static structure => new MapCoordinate(structure.HexX, Y: structure.HexY, MapLevel: structure.HexLevel));
        foreach (SeatSite site in scout.Sites)
        {
            _pays.Add(site.Number, value: SeatPay.Of(site, own: own.GetValueOrDefault(site.Place)));
        }
    }

    /// <summary>Whether the place pays the seat something each day, or does so after a rebuild.</summary>
    public bool IsPaying(SeatSite site) => _pays[site.Number].Amount != 0 || site.IsRazed;

    /// <summary>What the place pays the seat each day, as text.</summary>
    public string PayText(SeatSite site) => _pays[site.Number].Text;

    /// <summary>The towns that the seat can take, the one that an own army reaches first in front.</summary>
    /// <param name="named">The places that something else in the view names. Their lines stay.</param>
    /// <param name="hasFacts">Whether a line has more than the owner and the pay of the place.</param>
    public SeatTailList ReadTowns(IReadOnlySet<int> named, bool hasFacts)
    {
        SeatSite[] towns = [.. _scout.Sites.Where(IsTarget)
            .OrderBy(town => _reach.FirstNightCount(town) ?? int.MaxValue)
            .ThenBy(town => NearestDistance(_scout, place: town.Place))
            .ThenBy(static town => town.Number)];
        int spareCount = Math.Max(0, LongestTownList - towns.Count(town => IsNeeded(town, named: named)));
        HashSet<int> shown = [.. towns.Where(town => !IsNeeded(town, named: named)).Take(spareCount).Select(static town => town.Number)];
        return new SeatTailList([.. towns.Where(town => IsNeeded(town, named: named) || shown.Contains(town.Number)).Select(LineFor)], totalCount: towns.Length, rest: "more towns further away");

        SeatListLine LineFor(SeatSite town)
        {
            (string text, IReadOnlyList<SeatOffer> offers) = _reach.Read(town);
            return new SeatListLine($"{(hasFacts ? PlaceLine(town) : ShortLine(town))}.{text}", isNeeded: IsNeeded(town, named: named), use: _reach.UseOf(town), offers: offers);
        }
    }

    /// <summary>
    /// The other places that are not of the seat. What something names comes first, then the ones that pay most, and of two
    /// that pay the same the nearer one. A place whose pay nobody knows stands behind all that pay and before the ones that
    /// pay nothing. So the lowest pay and the longest way fall out first.
    /// </summary>
    public SeatTailList ReadOthers(IReadOnlySet<int> named, bool hasFacts)
    {
        SeatSite[] sites = [.. _scout.Sites.Where(site => !IsTarget(site) && (site.Owner != _scout.Seat.Index || site.IsVictorySite))
            .OrderByDescending(site => IsNeeded(site, named: named))
            .ThenByDescending(site => _pays[site.Number].Amount is not (null or 0))
            .ThenByDescending(site => _pays[site.Number].Amount is null)
            .ThenByDescending(site => _pays[site.Number].Amount)
            .ThenByDescending(IsInteresting)
            .ThenBy(site => NearestDistance(_scout, place: site.Place))
            .ThenBy(static site => site.Number)];
        int neededCount = sites.Count(site => IsNeeded(site, named: named));
        SeatSite[] full = [.. sites.Where(site => IsNeeded(site, named: named) || IsInteresting(site)).Take(Math.Max(neededCount, val2: LongestPlaceList))];
        SeatSite[] rest = [.. sites.Where(site => !full.Contains(site))];
        SeatSite[] paying = [.. rest.Where(site => _pays[site.Number].Amount != 0 || IsInteresting(site))];
        SeatSite[] poor = [.. rest.Where(site => !paying.Contains(site))];
        List<SeatListLine> lines =
        [
            .. full.Select(site => new SeatListLine(hasFacts ? PlaceLine(site) : ShortLine(site), isNeeded: IsNeeded(site, named: named), use: UseOf(site), offers: [])),
            .. paying.Take(LongestShortList).Select(site => new SeatListLine(ShortLine(site), isNeeded: false, use: UseOf(site), offers: [])),
        ];
        if (poor.Length != 0)
        {
            string names = string.Join("; ", values: poor.Take(LongestPoorList).Select(static site => SeatView.Line($"P{site.Number} {site.Name} {SeatView.PlaceText(site.Place)}")));
            lines.Add(new SeatListLine($"Places that pay nothing: {names}{(poor.Length > LongestPoorList ? SeatView.Line($"; and {poor.Length - LongestPoorList} more") : "")}", isNeeded: false, use: SeatUse.PoorPlace, offers: [], count: poor.Length));
        }

        return new SeatTailList(lines, totalCount: sites.Length, rest: "more places with less pay or a longer way");
    }

    /// <summary>How far the nearest army or place of the seat is.</summary>
    public static int NearestDistance(SeatScout scout, MapCoordinate place)
        => scout.Player.Armies.Select(static army => army.Location)
            .Concat(scout.Player.Structures.Select(static structure => new MapCoordinate(structure.HexX, Y: structure.HexY, MapLevel: structure.HexLevel)))
            .Select(own => SeatScout.Distance(own, second: place))
            .DefaultIfEmpty(int.MaxValue)
            .Min();

    private SeatUse UseOf(SeatSite site) => _pays[site.Number].Amount == 0 ? SeatUse.PoorPlace : SeatUse.Place;

    private bool IsInteresting(SeatSite site) => SeatArmies.IsInteresting(_scout, site: site);

    private bool IsTarget(SeatSite site) => site.Kind == SeatSiteKind.Town && IsInteresting(site);

    private static bool IsNeeded(SeatSite site, IReadOnlySet<int> named) => named.Contains(site.Number) || site.IsVictorySite;

    private string PlaceLine(SeatSite site)
    {
        string marks = string.Concat(
            site is { HasWalls: true, IsGuarded: true } && site.Owner != _scout.Seat.Index ? ", walls" : "",
            SeatView.TalkText(site.WouldTalk, isSeen: site.IsSeen, terms: _scout.FindTerms(site)),
            site.IsSearched ? ", searched" : "",
            PayText(site));
        return SeatView.Line($"P{site.Number} {(site.Kind == SeatSiteKind.Town && site.SeenDay is not null ? "Town " : "")}{site.Name} {SeatView.PlaceText(site.Place)} {StateText(site)}{marks}{(site.IsVictorySite ? ", you need it to win" : "")}");
    }

    private string ShortLine(SeatSite site)
        => SeatView.Line($"P{site.Number} {site.Name} {SeatView.PlaceText(site.Place)}{(site is { IsOwnerKnown: true, Owner: { } owner } ? $" {_scout.NameOf(owner)}" : "")}{PayText(site)}");

    // Who owns a site and who is in it, as far as the seat knows.
    private string StateText(SeatSite site)
    {
        if (site.Owner == _scout.Seat.Index)
        {
            return "yours";
        }

        string owner = site.LostDay is { } day ? SeatView.Line($"you lost it on day {day}, owner unknown") : site.SeenDay is null ? "owner unknown" : site.Owner is { } known ? SeatView.OwnerText(_scout, owner: known) : "without an owner";
        string army = !SeatLand.IsClosed(site, seat: _scout.Seat.Index)
            ? ""
            : _scout.FindGarrison(site) is { } garrison
            ? SeatView.Line($", E{garrison.Number} inside{(garrison.IsSeen ? "" : SeatView.Line($" on day {garrison.SeenDay}"))}")
            : _scout.SeesEmpty(site) ? ", no army seen inside" : ", army unknown";
        return $"{owner}, {SeatView.SightingText(site.IsSeen, seenDay: site.SeenDay, hasLeft: false)}{army}";
    }
}

/// <summary>
/// What a place pays the seat each day. An own place has the number of the game for today. Any other one has what it pays
/// without any work once the seat owns it, by the newest look at it and by nothing else (<see cref="SeatYield"/>).
/// </summary>
internal sealed class SeatPay
{
    private SeatPay(int? amount, string text)
    {
        Amount = amount;
        Text = $", {text}";
    }

    /// <summary>Gold and power together, or null when the seat does not know what the place pays.</summary>
    public int? Amount { get; }

    /// <summary>The words for the line of the place.</summary>
    public string Text { get; }

    /// <param name="own">The place on the map when it is one of the seat, or null.</param>
    public static SeatPay Of(SeatSite site, PlayerStructure? own)
    {
        if (own is { IsRazed: false })
        {
            return Of("pays", gold: own.GetIncome(), power: own.GetPower());
        }

        if (site.Yield is not { } yield)
        {
            return new SeatPay(amount: null, text: $"{(site.IsRazed ? "razed, " : "")}pay unknown");
        }

        string start = site.IsRazed ? SeatView.Line($"razed, a rebuild for {yield.RebuildGold} gold in {yield.RebuildDays} days pays") : "pays";
        return Of(yield.CanChange ? $"{start} about" : start, gold: yield.Gold, power: yield.Power);
    }

    private static SeatPay Of(string start, int gold, int power)
    {
        string[] parts = [.. gold == 0 ? Array.Empty<string>() : [SeatView.Line($"{gold} gold")], .. power == 0 ? Array.Empty<string>() : [SeatView.Line($"{power} power")]];
        return new SeatPay(gold + power, text: $"{start} {(parts.Length == 0 ? "nothing" : string.Join(" and ", values: parts))}");
    }
}
