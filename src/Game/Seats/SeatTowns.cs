using System.Globalization;
using Aow.Game.Combat;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;

namespace Aow.Game.Seats;

/// <summary>
/// The part of a view about the own places: each town with its work and the units that it can build, the other places with
/// what they pay, and the works of the production window, one line for each kind of work.
/// </summary>
internal sealed class SeatTowns
{
    private readonly SeatScout _scout;
    private readonly SeatPlaces _places;
    private readonly List<SeatOffer> _offers = [];
    private readonly List<SeatOffer> _rareOffers = [];
    private readonly List<(string Text, bool IsInstallation)> _works = [];
    private readonly List<string> _rareWorks = [];

    /// <summary>A danger names so many units of a town that are ready in time.</summary>
    private const int LongestDefenseList = 2;

    private readonly Dictionary<int, (string Text, string List, string Handles)> _builds = [];

    /// <summary>The own places that build units and have no work, also the ones without a unit that they can build now.</summary>
    public IReadOnlyList<string> IdlePlaces { get; }

    public SeatTowns(SeatScout scout, SeatPlaces places)
    {
        _scout = scout;
        _places = places;
        (PlayerStructure Structure, SeatSite Site)[] own = [.. OwnStructures()];
        (City City, SeatSite Site)[] idle = [.. own.Where(static entry => entry.Structure is City && SeatWorkOffer.ProductionOf(entry.Structure) is { Queue.Count: 0 }).Select(static entry => ((City)entry.Structure, entry.Site))];
        IdlePlaces = [.. own.Where(static entry => SeatWorkOffer.ProductionOf(entry.Structure) is { Queue.Count: 0 }).Select(static entry => SubjectOf(entry.Site))];
        foreach ((PlayerStructure structure, SeatSite site) in own)
        {
            _builds.Add(site.Number, value: ReadBuilds(structure, site: site));
        }

        AddWalls(idle);
        AddUpgrades(idle);
        AddInstallations(own);
        AddStops(own);
        AddRebuilds();
        AddMigrations(idle);
        AddLoots(idle);
        AddRazes(own);
    }

    /// <summary>Adds the lines and the offers.</summary>
    /// <param name="named">The places that an order names. They stay in any case.</param>
    /// <param name="hasPoorSites">Whether the other places that pay nothing are in it.</param>
    /// <param name="hasRareWorks">Whether the works are in it that a town seldom needs.</param>
    /// <param name="hasInstallations">Whether the towns offer to install a unit.</param>
    /// <param name="sharesBuildLists">Whether a town that builds the same units as an earlier one names that one.</param>
    public void Read(SeatDangers dangers, IReadOnlySet<int> named, bool hasPoorSites, bool hasRareWorks, bool hasInstallations, bool sharesBuildLists, List<string> lines, List<SeatOffer> offers)
    {
        List<string> otherSites = [];
        List<(int Number, string Text)> poorSites = [];
        Dictionary<string, string> sharedLists = [];
        foreach ((PlayerStructure structure, SeatSite site) in OwnStructures())
        {
            string place = SeatView.PlaceText(site.Place), builds = BuildsOf(site);
            if (structure is City city)
            {
                string garrison = SeatUnits.FindArmy(_scout.Map, location: site.Place) is null ? ", no army inside" : "";
                lines.Add($"{SubjectOf(site)} City {city.GetName()} {place} {WorkText(city.Production)}{_places.PayText(site)}{garrison}{UnrestText(city)}{dangers.Text(site.Place)}{(builds.Length == 0 ? IdleText(city) : builds)}");
                continue;
            }

            string work = SeatWorkOffer.ProductionOf(structure) is { } production ? $" {WorkText(production)}" : structure.Building ? " not ready yet" : "";
            string start = $"{SubjectOf(site)} {structure.GetName()} {place}{work}", end = $"{dangers.ReachText(site.Place)}{builds}";
            if (_places.IsPaying(site))
            {
                otherSites.Add($"{start}{_places.PayText(site)}{end}");
            }
            else
            {
                poorSites.Add((site.Number, $"{start}{end}"));
            }
        }

        AddList("Your other sites", texts: otherSites, lines: lines);
        AddList("Your sites that pay nothing", texts: [.. poorSites.Where(entry => hasPoorSites || named.Contains(entry.Number)).Select(static entry => entry.Text)], lines: lines);
        lines.AddRange(_works.Where(work => hasInstallations || !work.IsInstallation).Select(static work => work.Text));
        offers.AddRange(_offers.Where(offer => hasInstallations || offer is not SeatInstallOffer));
        if (hasRareWorks)
        {
            lines.AddRange(_rareWorks);
            offers.AddRange(_rareOffers);
        }

        // Towns of one race and level build the same units for the same prices.
        string BuildsOf(SeatSite site)
        {
            (string text, string list, string handles) = _builds[site.Number];
            return !sharesBuildLists || list.Length == 0 || sharedLists.TryAdd(list, value: SubjectOf(site)) ? text : $": {handles} are the units of {sharedLists[list]}";
        }
    }

    private static string SubjectOf(SeatSite site) => SeatView.Line($"{(site.Kind == SeatSiteKind.Town ? "S" : "P")}{site.Number}");

    private static string WorkText(ProductionControl production)
        => production.Queue.Count == 0 ? "idle" : production.Status == ProductionControlStatus.Producing ? SeatView.Line($"{production.Queue[0].GetNameProgressive()}, {production.Settings.TurnsLeft} days left") : "waits for gold";

    private static void AddList(string title, IReadOnlyList<string> texts, List<string> lines)
    {
        if (texts.Count != 0)
        {
            lines.Add($"{title}: {string.Join("; ", values: texts)}");
        }
    }

    // The seat sees every field around its own sites, so the record has them.
    private IEnumerable<(PlayerStructure Structure, SeatSite Site)> OwnStructures()
    {
        Player player = _scout.Player;
        for (int i = 0; i < player.Structures.Count; i++)
        {
            PlayerStructure structure = player.Structures[i];
            yield return (structure, _scout.FindSite(new MapCoordinate(structure.HexX, Y: structure.HexY, MapLevel: structure.HexLevel))!);
        }
    }

    // The units that the place starts to build now.
    private (string Text, string List, string Handles) ReadBuilds(PlayerStructure structure, SeatSite site)
    {
        List<string> builds = [], units = [], handles = [];
        if (SeatWorkOffer.ProductionOf(structure) is { Queue.Count: 0 } production)
        {
            string subject = SubjectOf(site);
            for (int slot = 0; slot < production.UnitProductions.Count; slot++)
            {
                if (SeatBuildOffer.CanBuild(production, slot: slot).IsAllowed)
                {
                    int unitIndex = production.UnitProductions[slot].UnitIndex;
                    string unitName = NameOfUnit(unitIndex), handle = SeatView.Line($"{subject}.{slot}");
                    units.Add(SeatView.Line($"{slot} {unitName} {production.UnitProductionGold(slot)}/{production.UnitProductionGoldUpkeep(slot)}/{production.UnitProductionTime(slot)}"));
                    builds.Add($"{subject}.{units[^1]}");
                    handles.Add(handle);
                    _offers.Add(new SeatBuildOffer(handle, subject: subject, place: site.Place, placeName: structure.GetName(), slot: slot, unitIndex: unitIndex, unitName: unitName));
                }
            }
        }

        return (builds.Count == 0 ? "" : $": {string.Join("; ", values: builds)}", List: string.Join("; ", values: units), Handles: string.Join(' ', values: handles));
    }

    // The window of the town says it in a word.
    private static string UnrestText(City city)
        => city.RebellionChance is not 0 and var chance ? string.Format(CultureInfo.InvariantCulture, format: SeatText.Unrest, arg0: chance) : "";

    /// <summary>The orders at the town that bring walls or a unit within so many days.</summary>
    public IReadOnlyList<string> DefensesOf(int town, int days, int longestList)
    {
        SeatSite site = _scout.FindSite(town)!;
        SeatWorkOffer[] works = [.. _offers.OfType<SeatWorkOffer>().Where(offer => offer.Place == site.Place)];
        ProductionControl? production = SeatWorkOffer.FindProduction(_scout.Map, place: site.Place, seat: _scout.Seat);
        IEnumerable<(string Text, int Days)> builds = from build in works.OfType<SeatBuildOffer>()
                                                      let time = production!.UnitProductionTime(build.Slot)
                                                      where time <= days
                                                      orderby production!.UnitProductionGold(build.Slot) descending
                                                      select ($"{build.Handle} {build.UnitName}", time);
        IEnumerable<(string Text, int Days)> walls = works.OfType<SeatWallOffer>().Select(wall => (wall.Handle, _scout.Map.MapContainer.GetField(site.Place.X, site.Place.Y, site.Place.MapLevel).FindNoneTransparentHexSprite<City>()!.FortifyTime())).Where(wall => wall.Item2 <= days);
        return [.. walls.Concat(builds.Take(Math.Min(longestList, val2: LongestDefenseList))).Select(static work => SeatView.Line($"{work.Text} {work.Days}d"))];
    }

    // A town whose list of units is empty says why, so that nobody takes it for a town that works.
    private string IdleText(City city)
    {
        ProductionControl production = city.Production;
        int[] prices = [.. Enumerable.Range(0, count: production.Queue.Count == 0 ? production.UnitProductions.Count : 0).Where(slot => production.UnitProductions[slot].Researched).Select(production.UnitProductionGold)];
        return prices.Length != 0 && prices.Min() is var price && price > _scout.Player.Gems ? SeatView.Line($", its cheapest unit costs {price} gold") : "";
    }

    private void AddWalls(IReadOnlyList<(City City, SeatSite Site)> towns)
    {
        List<(string Price, string Name)> texts = [], dearTexts = [];
        foreach ((City city, SeatSite site) in towns)
        {
            if (city.FortifyCost() is not { } cost || !city.CanFortify(queue: false).IsAllowed)
            {
                continue;
            }

            string subject = SubjectOf(site), handle = $"{subject}.wall", kind = city.WallType == (int)WallType.None ? "wood" : "stone";
            SeatWallOffer offer = new(handle, subject: subject, place: site.Place, placeName: city.GetName());
            string facts = SeatView.Line($"{cost} {kind}");
            AddPriced(offer, text: (facts, handle), dearText: (facts, subject), texts: texts, dearTexts: dearTexts);
        }

        AddWork(SeatView.Line($"Walls, in {towns.Select(static town => town.City.FortifyTime()).FirstOrDefault()} days, for gold"), texts: ByPrice(texts), dearTexts: ByPrice(dearTexts));
    }

    private void AddUpgrades(IReadOnlyList<(City City, SeatSite Site)> towns)
    {
        List<(string Price, string Name)> texts = [], dearTexts = [];
        foreach ((City city, SeatSite site) in towns.Where(static town => town.City.CanUpgrade(queue: false).IsAllowed))
        {
            string subject = SubjectOf(site), handle = $"{subject}.up";
            SeatUpgradeOffer offer = new(handle, subject: subject, place: site.Place, placeName: city.GetName());
            string facts = SeatView.Line($"{city.UpgradeCost()} to level {city.UpgradeLevel + 1}");
            AddPriced(offer, text: (facts, handle), dearText: (facts, subject), texts: texts, dearTexts: dearTexts);
        }

        AddWork(SeatView.Line($"Upgrade of a town, in {towns.Select(static town => town.City.UpgradeTime()).FirstOrDefault()} days, for gold. Then it can install the units of that level"), texts: ByPrice(texts), dearTexts: ByPrice(dearTexts));
    }

    private void AddInstallations(IReadOnlyList<(PlayerStructure Structure, SeatSite Site)> places)
    {
        List<string> texts = [], dearTexts = [];
        foreach ((PlayerStructure structure, SeatSite site) in places)
        {
            if (SeatWorkOffer.ProductionOf(structure) is not { Queue.Count: 0 } production)
            {
                continue;
            }

            string subject = SubjectOf(site);
            for (int slot = 0; slot < production.UnitProductions.Count; slot++)
            {
                if (production.UnitProductions[slot].Researched || !production.CanResearchUnit(slot, isQueued: false).IsAllowed)
                {
                    continue;
                }

                int unitIndex = production.UnitProductions[slot].UnitIndex;
                string name = NameOfUnit(unitIndex), handle = SeatView.Line($"{subject}.install.{slot}");
                string facts = SeatView.Line($"{name} {production.UnitResearchGold(slot)}/{production.UnitResearchTime(slot)}");
                SeatInstallOffer offer = new(handle, subject: subject, place: site.Place, placeName: structure.GetName(), slot: slot, unitIndex: unitIndex, unitName: name);
                AddPriced(offer, text: $"{handle} {facts}", dearText: $"{subject} {facts}", texts: texts, dearTexts: dearTexts);
            }
        }

        AddWork("Install a unit for gold/days, so that the place can build it", texts: texts, dearTexts: dearTexts, isInstallation: true);
    }

    private void AddStops(IReadOnlyList<(PlayerStructure Structure, SeatSite Site)> places)
    {
        List<string> texts = [];
        foreach ((PlayerStructure structure, SeatSite site) in places)
        {
            if (SeatWorkOffer.ProductionOf(structure) is { Queue.Count: not 0 } production)
            {
                string subject = SubjectOf(site), handle = $"{subject}.stop";
                texts.Add(SeatView.Line($"{handle} {production.CancelProductionReturnGold()}"));
                _offers.Add(new SeatStopWorkOffer(handle, subject: subject, place: site.Place, placeName: structure.GetName()));
            }
        }

        AddWork("Stop the work and get this gold back", texts: texts, dearTexts: []);
    }

    private void AddRebuilds()
    {
        List<string> texts = [], dearTexts = [];
        foreach (Army army in _scout.Player.Armies)
        {
            if (SeatRebuildOffer.FindRuin(_scout.Map, place: army.Location) is not { } ruin
                || _scout.FindSite(new MapCoordinate(ruin.HexX, Y: ruin.HexY, MapLevel: ruin.HexLevel)) is not { } site
                || SeatRebuildOffer.FindBuilder(army, leader: _scout.Player.Leader) is not { } builder)
            {
                continue;
            }

            (int cost, int days) = ruin.RebuildInfo;
            string subject = SeatGroup.Of(army).Name, handle = SeatView.Line($"{subject}.rebuild.P{site.Number}");
            SeatRebuildOffer offer = new(handle, subject: subject, place: army.Location, placeName: ruin.GetName(), builder: new SeatUnit(builder.UnitId, Name: builder.GetName()));
            string facts = SeatView.Line($"{ruin.GetName()} {cost}/{days} by unit {army.Units.IndexOf(builder)}");
            AddPriced(offer, text: $"{handle} {facts}", dearText: $"{subject} {facts}", texts: texts, dearTexts: dearTexts);
        }

        AddWork("Rebuild a razed place for gold/days, the unit that does it is used up", texts: texts, dearTexts: dearTexts);
    }

    private void AddMigrations(IReadOnlyList<(City City, SeatSite Site)> towns)
    {
        List<string> texts = [];
        foreach ((City city, SeatSite site) in towns)
        {
            string subject = SubjectOf(site);
            List<string> days = [];
            MigrationList migrations = city.CreateMigrationSelection();
            for (int i = 0; i < migrations.Count; i++)
            {
                (int race, int time) = (migrations[i].Race, migrations[i].Time);
                string handle = SeatView.Line($"{subject}.migrate.{race}"), name = NameOfRace(race);
                days.Add(SeatView.Line($"{handle} {name} {time}"));
                _rareOffers.Add(new SeatMigrateOffer(handle, subject: subject, place: site.Place, placeName: city.GetName(), race: race, raceName: name));
            }

            migrations.Dispose();
            if (days.Count != 0)
            {
                texts.Add($"{NameOfRace(city.Race)} leave for {string.Join(", ", values: days)}");
            }
        }

        if (texts.Count != 0)
        {
            _rareWorks.Add($"Bring another race into a town, for no gold and so many days, the race that leaves likes you 15 less: {string.Join("; ", values: texts)}");
        }
    }

    private void AddLoots(IReadOnlyList<(City City, SeatSite Site)> towns)
    {
        List<string> texts = [];
        foreach ((City city, SeatSite site) in towns.Where(static town => town.City.CanLoot().IsAllowed))
        {
            string subject = SubjectOf(site), handle = $"{subject}.loot";
            texts.Add(SeatView.Line($"{handle} {city.Income * Loot.GoldIncomes}/{city.LootTime()}"));
            _rareOffers.Add(new SeatLootOffer(handle, subject: subject, place: site.Place, placeName: city.GetName()));
        }

        if (texts.Count != 0)
        {
            _rareWorks.Add($"Plunder a town, it pays gold after days and is a ruin then, its race likes you 30 less: {string.Join("; ", values: texts)}");
        }
    }

    private void AddRazes(IReadOnlyList<(PlayerStructure Structure, SeatSite Site)> places)
    {
        List<string> texts = [];
        foreach ((PlayerStructure structure, SeatSite site) in places)
        {
            // Only units inside burn a place, so a place without one asks no rule.
            if (!site.Fields.Any(field => SeatUnits.FindArmy(_scout.Map, location: field) is { } sprite && sprite.Army.Player == _scout.Seat) || !structure.CanRaze(_scout.Seat).IsAllowed)
            {
                continue;
            }

            string subject = SubjectOf(site), handle = $"{subject}.raze";
            texts.Add(handle);
            _rareOffers.Add(new SeatRazeOffer(handle, subject: subject, place: site.Place, placeName: structure.GetName()));
        }

        if (texts.Count != 0)
        {
            _rareWorks.Add($"Burn a place down today for no gold, the race of a town likes you 30 less: {string.Join(", ", values: texts)}");
        }
    }

    // An order that the seat cannot pay has its price and no handle.
    private void AddPriced<T>(SeatOffer offer, T text, T dearText, List<T> texts, List<T> dearTexts)
    {
        if (offer.Refusal(_scout, units: []) is null)
        {
            texts.Add(text);
            _offers.Add(offer);
        }
        else
        {
            dearTexts.Add(dearText);
        }
    }

    // Many towns pay the same for the same work, so a price stands once before them.
    private static IReadOnlyList<string> ByPrice(IEnumerable<(string Price, string Name)> works)
        => [.. works.GroupBy(static work => work.Price, elementSelector: static work => work.Name).Select(static group => $"{group.Key} {string.Join(' ', values: group)}")];

    private void AddWork(string title, IReadOnlyList<string> texts, IReadOnlyList<string> dearTexts, bool isInstallation = false)
    {
        if (texts.Count + dearTexts.Count != 0)
        {
            string offered = texts.Count == 0 ? "" : $" {string.Join("; ", values: texts)}", dear = dearTexts.Count == 0 ? "" : $"{(texts.Count == 0 ? "" : ".")} Too dear now: {string.Join("; ", values: dearTexts)}";
            _works.Add(($"{title}:{offered}{dear}", isInstallation));
        }
    }

    private string NameOfUnit(int unitIndex) => _scout.Player.Engine.GamePack.UnitResources[unitIndex].GetUnitName();

    private string NameOfRace(int race) => AbilityRules.TranslateResourceString(_scout.Player.Engine, text: GameTables.RaceNamesPluralTexts[race]);
}
