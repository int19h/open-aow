using Aow.Game.Session;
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
    private readonly Dictionary<MapCoordinate, Structure> _structures = [];
    private readonly Dictionary<int, SeatPay> _pays = [];

    public SeatPlaces(SeatScout scout, SeatLand land)
    {
        _scout = scout;
        _reach = new SeatTownReach(scout, land: land);
        for (int i = 0; i < scout.Map.StructureControl.Count; i++)
        {
            Structure structure = scout.Map.StructureControl[i]!;
            _ = _structures.TryAdd(new MapCoordinate(structure.HexX, Y: structure.HexY, MapLevel: structure.HexLevel), value: structure);
        }

        foreach (SeatSite site in scout.Sites)
        {
            _pays.Add(site.Number, value: SeatPay.Of(site, structure: _structures.GetValueOrDefault(site.Place), seat: scout.Seat));
        }
    }

    /// <summary>Whether the place pays the seat something each day, or would do so after a rebuild.</summary>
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
            return new SeatListLine($"{(hasFacts ? PlaceLine(town) : ShortLine(town))}.{text}", isNeeded: IsNeeded(town, named: named), offers: offers);
        }
    }

    /// <summary>
    /// The other places that are not of the seat. What something names comes first, then the ones that pay most, and of two
    /// that pay the same the nearer one. So the lowest pay and the longest way fall out first.
    /// </summary>
    public SeatTailList ReadOthers(IReadOnlySet<int> named, bool hasFacts)
    {
        SeatSite[] sites = [.. _scout.Sites.Where(site => !IsTarget(site) && (site.Owner != _scout.Seat.Index || site.IsVictorySite))
            .OrderByDescending(site => IsNeeded(site, named: named))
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
            .. full.Select(site => new SeatListLine(hasFacts ? PlaceLine(site) : ShortLine(site), isNeeded: IsNeeded(site, named: named), offers: [])),
            .. paying.Take(LongestShortList).Select(site => new SeatListLine(ShortLine(site), isNeeded: false, offers: [])),
        ];
        if (poor.Length != 0)
        {
            string names = string.Join("; ", values: poor.Take(LongestPoorList).Select(static site => SeatView.Line($"P{site.Number} {site.Name} {SeatView.PlaceText(site.Place)}")));
            lines.Add(new SeatListLine($"Places that pay nothing: {names}{(poor.Length > LongestPoorList ? SeatView.Line($"; and {poor.Length - LongestPoorList} more") : "")}", isNeeded: false, offers: [], count: poor.Length));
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
/// once the seat owns it: what its kind pays, and the crop fields that the seat saw around it.
/// </summary>
internal sealed class SeatPay
{
    private SeatPay(int gold, int power, bool isAbout, string start = "pays")
    {
        string[] parts = [.. gold == 0 ? Array.Empty<string>() : [SeatView.Line($"{gold} gold")], .. power == 0 ? Array.Empty<string>() : [SeatView.Line($"{power} power")]];
        Amount = gold + power;
        Text = parts.Length == 0 ? $", {start} nothing" : $", {start} {(isAbout ? "about " : "")}{string.Join(" and ", values: parts)}";
    }

    private SeatPay(string text) => Text = text;

    /// <summary>Gold and power together. A place whose pay is unknown has none.</summary>
    public int Amount { get; }

    /// <summary>The words for the line of the place.</summary>
    public string Text { get; }

    /// <param name="structure">The place on the map. Only what its kind always has comes from it, when the place is not of the seat.</param>
    public static SeatPay Of(SeatSite site, Structure? structure, PlayerId seat)
    {
        if (structure is not PlayerStructure place)
        {
            return new SeatPay(gold: 0, power: 0, isAbout: false);
        }

        if (site.Owner == seat.Index && !site.IsRazed)
        {
            return new SeatPay(gold: place.GetIncome(), power: place.GetPower(), isAbout: false);
        }

        bool hasCrops = place is PlayerCropStructure;
        if (hasCrops && site.SeenDay is null)
        {
            return new SeatPay("");
        }

        int gold = place.BasePay + (site.CropCount * PlayerCropStructure.CropIncome), power = place.PowerFor(seat);
        if (!site.IsRazed)
        {
            return new SeatPay(gold: gold, power: power, isAbout: hasCrops);
        }

        (int cost, int days) = place.RebuildInfo;
        return new SeatPay(gold: gold, power: power, isAbout: hasCrops, start: SeatView.Line($"razed, a rebuild for {cost} gold in {days} days pays"));
    }
}
