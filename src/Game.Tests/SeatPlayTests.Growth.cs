using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Seats;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>How a seat grows: the towns in reach, what each place pays, and what waits for an order.</summary>
public sealed class SeatPlayGrowthTests(ITestOutputHelper output) : SeatPlayTestBase(output)
{
    private static readonly PlayerId s_seat = PlayerId.Player1;
    private static readonly PlayerId s_enemy = PlayerId.Player10;

    [InstalledCreateFact]
    public Task AnArmyHoldsThePlaceWhereItStands() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        string first = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        City town = Town(map, player: s_seat);
        Army army = map.Players[s_seat].Armies[0];
        Put(map, sprite: army.FindArmyHexSprite()!, place: PlaceOf(town));
        Press(form, button: ResumeButton);
        rival.Send(form, reply: Reply(first, orders: """{"offer":"M.75"}"""));
        string second = WaitForNext(form, rival: rival, previous: first);
        string name = SeatGroup.Of(army).Name, hold = $"{name}.hold.P{Watch(map).FindSite(PlaceOf(town))!.Number}";
        Assert.Contains($"Armies without an order, they stay: {name}", string.Join('\n', values: rival.Status.View));
        Assert.Contains(hold, collection: rival.Status.Offers);
        rival.Send(form, reply: Reply(second, orders: $$"""{"offer":"{{hold}}"},{"offer":"END"}"""));
        _ = WaitForNext(form, rival: rival, previous: second);
        Assert.Equal((2, PlaceOf(town)), (map.Day, army.Location));
        Assert.Contains(rival.Status.View, line => line.Contains(" with the goal hold P", comparisonType: StringComparison.Ordinal) && line.EndsWith($" goes on with each END, {name}.stop ends that", comparisonType: StringComparison.Ordinal));
        Assert.DoesNotContain(rival.Status.View[^3].Split("they stay: ").Skip(1), names => names.Split(['.', ',']).Contains(name));
        Assert.DoesNotContain(hold, collection: rival.Status.Offers);
    });

    [InstalledCreateFact]
    public Task TheLineOfATownNamesTheArmiesForIt() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Army leaders = map.Players[s_seat].Leader!.ArmyOwner!;
        City town = FaceTown(map, sprite: leaders.FindArmyHexSprite());
        ArmyHexSprite guard = new(null) { Holder = map };
        guard.Army.SetPlayer(PlayerId.Independent);
        Assert.True(guard.Army.AddUnit(NewUnit(map, player: PlayerId.Independent, isConcealed: false)));
        guard.Army.Units[0].SetHitPoints(1);
        Put(map, sprite: guard, place: PlaceOf(town));
        SeatScout scout = Watch(map);
        SeatSite site = scout.FindSite(PlaceOf(town))!;
        string name = SeatGroup.Of(leaders).Name, take = $"{name}.take.P{site.Number}";
        string line = LineOf(scout, site: site);
        Assert.Contains(" inside", line);
        Assert.Contains($". {take} today with your leader, ", line);
        Assert.Contains("stronger", line);
        SeatView view = SeatView.Read(scout, play: 1, decision: 1);
        Assert.Contains(view.Offers, offer => offer.Handle == take && offer is SeatGoalOffer { Goal: SeatGoalKind.Take });

        // A wall stops units that neither pass, break nor shoot. A flier passes it.
        town.SetWallType(1);
        foreach (Troop troop in leaders.Units.Where(static troop => troop is not Hero).ToArray())
        {
            troop.Killed();
        }

        bool isStopped = map.Players[s_seat].Leader!.GetWallCombatFeatures() == WallCombatFeatures.None;
        string[] words = [" no unit for its walls"];
        Assert.Equal(!isStopped || CanCast(map.Players[s_seat].Leader!), actual: !LineOf(scout, site: site).Contains(words[0], comparisonType: StringComparison.Ordinal));
        Assert.True(leaders.AddUnit(NewUnit(map, player: s_seat, isWanted: static unit => unit.GetAbilityEnabled(AbilityId.Flying))));
        Assert.DoesNotContain(words[0], LineOf(scout, site: site));

        // An own town leaves the list, and one without a way says so.
        GiveSite(map, site: town, player: s_seat);
        guard.Owner = null;
        Assert.DoesNotContain(Facts(scout), line => line.StartsWith($"P{site.Number} Town", comparisonType: StringComparison.Ordinal));
    });

    // Terra sent slingers and archers eight times to a walled town without anybody inside, and no line said that they do not get in.
    [InstalledCreateFact]
    public Task TheWordAboutWallsIsTheAnswerOfTheBattle() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        Press(form, button: "Seat10Btn");
        StrategicMap map = form.UI.Engine.StrategicMap;
        const string Nobody = ", no unit for its walls", NobodyYet = ", no unit for its walls while nobody is inside", OneOfThree = ", only 1 of 3 units get at somebody behind its walls";
        ArmyHexSprite first = RaiseNamed(s_seat, names: ["Orc Swordsman"]);
        City town = FaceTown(map, sprite: first);
        MapCoordinate front = first.Army.Location;
        first.Army.Units[0].Killed();
        string climber = NameOfUnit(static unit => unit.GetAbilityEnabled(AbilityId.WallClimbing) && !unit.GetAbilityEnabled(AbilityId.Flying) && unit.GetAttack() > 3);
        foreach ((string[] names, int wall, string empty, string guarded) in new (string[] Names, int Wall, string Empty, string Guarded)[]
        {
            (["Orc Swordsman"], (int)WallType.Stone, Nobody, Nobody),
            (["Orc Archer"], (int)WallType.Stone, NobodyYet, ""),
            (["Goblin Wyvern Rider"], (int)WallType.Stone, "", ""),
            ([climber], (int)WallType.Wood, "", ""),
            (["Battering Ram"], (int)WallType.Wood, "", ""),
            (["Battering Ram", "Orc Swordsman", "Orc Swordsman"], (int)WallType.Wood, "", ""),
            (["Goblin Wyvern Rider", "Orc Swordsman", "Orc Swordsman"], (int)WallType.Stone, OneOfThree, OneOfThree),
            (["Orc Archer", "Orc Swordsman", "Orc Swordsman"], (int)WallType.Stone, NobodyYet, OneOfThree),
            (["Orc Swordsman"], (int)WallType.None, "", ""),
        })
        {
            Check(names, wall: wall, isEmpty: true, expected: empty);
            Check(names, wall: wall, isEmpty: false, expected: guarded);
        }

        // Somebody of whom nothing is known answers like a plain unit, for each unit of the game and for the leader.
        UnitResourceList resources = map.Engine.GamePack.UnitResources;
        Troop[] plain = [.. RaiseNamed(PlayerId.Independent, names: ["Orc Swordsman"]).Army.Units];
        List<WallOutlook> outlooks = [];
        foreach (Troop troop in Enumerable.Range(0, count: resources.Count).Select(resources.GetUnitResourceOrNull).OfType<UnitResource>().Select(UnitOf).Append<Troop>(map.Players[s_seat].Leader!))
        {
            WallOutlook unknown = FastBattle.ReadWallOutlook(map, attackers: [troop], defenders: null, place: PlaceOf(town));
            Assert.Equal((troop.GetName(), FastBattle.ReadWallOutlook(map, attackers: [troop], defenders: plain, place: PlaceOf(town))), (troop.GetName(), unknown));
            outlooks.Add(unknown);
        }

        Assert.Contains(outlooks, static outlook => outlook.ReacherCount != 0);
        Assert.Contains(outlooks, static outlook => outlook.HeldUpCount != 0);

        Unit UnitOf(UnitResource resource)
        {
            Unit unit = new(null) { Holder = map, Player = s_seat };
            unit.SetUnitResource(resource);
            ArmyHexSprite sprite = new(null) { Holder = map };
            sprite.Army.SetPlayer(s_seat);
            Assert.True(sprite.Army.AddUnit(unit));
            return unit;
        }

        string NameOfUnit(Predicate<Unit> isWanted) => NewUnit(map, player: s_seat, isWanted: isWanted).GetName();

        void Check(string[] names, int wall, bool isEmpty, string expected)
        {
            string label = $"{string.Join(", ", values: names)}, wall {wall}, {(isEmpty ? "empty" : "guarded")}";
            ArmyHexSprite attackers = RaiseNamed(s_seat, names: names);
            Put(map, sprite: attackers, place: front);
            town.WallType = wall;
            if (!isEmpty)
            {
                ArmyHexSprite guards = RaiseNamed(PlayerId.Independent, names: ["Orc Archer"]);
                guards.Army.Units[0].SetHitPoints(1);
                Put(map, sprite: guards, place: PlaceOf(town));
            }

            SeatScout scout = Watch(map);
            SeatSite site = scout.FindSite(PlaceOf(town))!;
            string name = SeatGroup.Of(attackers.Army).Name;
            string[] facts = Facts(scout);
            string take = Assert.Single(facts, line => line.StartsWith($"P{site.Number} ", comparisonType: StringComparison.Ordinal)).Split($"{name}.take.P{site.Number} ")[1].Split(';')[0];
            string attack = facts.First(line => line.StartsWith($"{name}.attack.", comparisonType: StringComparison.Ordinal) && line.Contains(" today, cost ", comparisonType: StringComparison.Ordinal));
            Assert.Equal((label, expected), (label, WallWords(take)));
            Assert.Equal((label, expected), (label, WallWords(attack)));
            Assert.Equal(
                (label, expected is Nobody or NobodyYet ? $" ({expected[2..]})" : ""),
                (label, facts.First(line => line.StartsWith($"goals to choose {name}.take.P{site.Number}", comparisonType: StringComparison.Ordinal)).Split($"{name}.take.P{site.Number}")[1].Split(", ")[0]));

            // The battle itself gives the same answer.
            int battleCount = scout.Battles().Count();
            SeatOffer order = Assert.Single(SeatView.Read(scout, play: 1, decision: 1).Offers, offer => offer.Handle == attack.Split(' ')[0]);
            SeatProgress progress = Carry(form, scout: scout, offer: order);
            for (int i = 0; i < 4 && progress.State == SeatOrderState.Running; i++)
            {
                RunUntilQuiet(form, () => !scout.Player.IsBusy);
                scout.Observe();
                progress = order.Continue(scout, units: order.Units, isWanted: true);
            }

            CombatEventLog[] battles = [.. scout.Battles().Skip(battleCount)];
            Assert.Equal((label, expected is Nobody or NobodyYet), (label, battles.Any(static battle => battle.Logbook.FinalData is { CombatResult: (int)CombatResult.CannotBreachWall, Round: 0 })));
            foreach (Troop troop in map.Players[s_seat].Armies.Where(army => SeatScout.Distance(army.Location, second: PlaceOf(town)) < 4).SelectMany(static army => army.Units).ToArray())
            {
                troop.Killed();
            }

            SeatUnits.FindArmy(map, location: PlaceOf(town))?.Owner = null;
            GiveSite(map, site: town, player: PlayerId.Independent);
        }

        static string WallWords(string line) => string.Concat(line.Split(", ").Where(static part => part.Contains("its walls", comparisonType: StringComparison.Ordinal)).Select(static part => $", {part.TrimEnd('.')}"));

        ArmyHexSprite RaiseNamed(PlayerId player, string[] names)
        {
            ArmyHexSprite sprite = new(null) { Holder = map };
            sprite.Army.SetPlayer(player);
            Assert.All(names, name => Assert.True(sprite.Army.AddUnit(NewUnit(map, player: player, isWanted: unit => unit.GetName() == name))));
            return sprite;
        }
    });

    [InstalledCreateFact]
    public Task EachPlaceSaysWhatItPaysOnceTheSeatOwnsIt() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        map.SetFogEnabled(false);
        PlayerStructure[] foreign = [.. Enumerable.Range(0, count: map.StructureControl.Count).Select(index => map.StructureControl[index]).OfType<PlayerStructure>().Where(structure => structure.Player != s_seat && !structure.IsRazed && new SeatLand(Watch(map)).NeighborsOf(PlaceOf(structure)).Append(PlaceOf(structure)).All(field => SeatUnits.FindArmy(map, location: field) is null))];
        Dictionary<string, int> kinds = [];
        foreach (PlayerStructure structure in foreign)
        {
            string text = PayOf(map, structure: structure);
            GiveSite(map, site: structure, player: s_seat);
            (int gold, int power) = (structure is PlayerCropStructure farm ? structure.PayWithoutWork(farm.GetCropCount()) : structure is ProductionPlace { MagicSphere: MagicSphere.None } ? structure is Shipyard ? 0 : 12 : structure.GetIncome(), structure.GetPower());
            Assert.Equal(Words(gold, power: power, isAbout: structure is PlayerCropStructure), actual: text);

            // The own line has the number of the game for today.
            Assert.Equal(Words(structure.GetIncome(), power: structure.GetPower(), isAbout: false), actual: PayOf(map, structure: structure));
            GiveSite(map, site: structure, player: s_enemy);
            Assert.Equal(text, actual: PayOf(map, structure: structure));
            string kind = $"{structure.GetType().Name}{(structure is ProductionPlace node ? $" {node.MagicSphere}" : "")}{(power != 0 ? " with power" : "")}";
            kinds[kind] = kinds.GetValueOrDefault(kind) + 1;
        }

        Console.WriteLine(string.Join(", ", values: kinds.Select(static kind => $"{kind.Value} {kind.Key}")));
        Assert.Contains(kinds.Keys, static kind => kind.EndsWith(" with power", comparisonType: StringComparison.Ordinal) && !kind.StartsWith("PowerNode", comparisonType: StringComparison.Ordinal));
        Assert.True(kinds.Count > 8);

        // A razed mine pays nothing. Its line has the price of a rebuild, as the window of a builder has it.
        Mine mine = foreign.OfType<Mine>().First();
        mine.SetRazed(true);
        (int cost, int days) = mine.RebuildInfo;
        Assert.Equal($", razed, a rebuild for {cost} gold in {days} days pays 10 gold", actual: PayOf(map, structure: mine));

        // What something names comes first, then the highest pay, and of two that pay the same the nearer one.
        SeatScout scout = Watch(map);
        SeatSite poor = scout.FindSite(PlaceOf(foreign.OfType<Tower>().First()))!;
        SeatTailList list = new SeatPlaces(scout, land: new SeatLand(scout)).ReadOthers(new SortedSet<int> { poor.Number }, hasFacts: true);
        string[] lines = [.. list.Lines];
        Assert.StartsWith($"P{poor.Number} ", lines[0]);
        int[] pays = [.. lines.Skip(1).Where(static line => line.Contains(", pays ", comparisonType: StringComparison.Ordinal)).Select(PayIn)];
        Assert.Equal(pays.OrderDescending(), actual: pays);
        while (list.LeastUse is not null)
        {
            list.Shorten();
        }

        Assert.Equal(2, actual: list.Lines.Count());

        // A guild without work and a town without work pay exactly this after the take.
        foreach (PlayerStructure idle in foreign.Where(static structure => structure is City or (ProductionPlace { MagicSphere: MagicSphere.None } and not Shipyard)))
        {
            string text = PayOf(map, structure: idle);
            GiveSite(map, site: idle, player: s_seat);
            Assert.Equal(0, actual: SeatWorkOffer.ProductionOf(idle)?.Queue.Count);
            (idle as City)?.UpdateIncome();
            Assert.Equal(text.Replace("about ", newValue: "", comparisonType: StringComparison.Ordinal), actual: PayOf(map, structure: idle));
        }

        static int PayIn(string line) => line.Split([", pays about ", ", pays "], options: StringSplitOptions.None)[^1].Split(' ')[0] is var number && number == "nothing" ? 0 : int.Parse(number, provider: System.Globalization.CultureInfo.InvariantCulture);

        static string Words(int gold, int power, bool isAbout)
            => gold == 0 && power == 0 ? ", pays nothing" : $", pays {(isAbout ? "about " : "")}{(gold == 0 ? "" : $"{gold} gold")}{(gold != 0 && power != 0 ? " and " : "")}{(power == 0 ? "" : $"{power} power")}";
    });

    [InstalledCreateFact]
    public Task ThePayOfAPlaceTellsNothingFromUnderTheFog() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        ArmyHexSprite outpost = Raise(map, player: s_seat, isConcealed: false);
        CitiesOf(map).First(static city => city.Player == PlayerId.Independent).SetCropCount(3);
        City town = FaceTown(map, sprite: outpost);
        SeatScout scout = Watch(map);
        int cropCount = town.GetCropCount();
        Assert.NotEqual(0, actual: cropCount);
        string seen = PayOf(scout, structure: town);
        Assert.Equal($", pays about {town.PayWithoutWork(cropCount)} gold", actual: seen);
        map.Remove(outpost);
        Put(map, sprite: outpost, place: map.MapContainer[0].Fields.ToArray().Where(field => IsFree(map, field: field, terrain: TerrainType.Grass) && outpost.Army.CanPlace(field.HexX, field.HexY, mapLevel: 0)).Select(static field => field.MapCoordinate).MaxBy(field => SeatScout.Distance(field, second: PlaceOf(town))));
        string[] facts = Facts(scout);

        // The fields burn, and the line stays as the seat saw it.
        town.SetCropCount(0);
        Assert.Equal(facts, actual: Facts(scout));
        Assert.Equal(seen, actual: PayOf(scout, structure: town));

        // A look at it brings the new number, and a record over a save keeps it.
        map.Remove(outpost);
        Put(map, sprite: outpost, place: new SeatLand(scout).NeighborsOf(PlaceOf(town)).First(field => outpost.Army.CanPlace(field.X, field.Y, mapLevel: 0)));
        scout.Observe();
        Assert.NotEqual(seen, actual: PayOf(scout, structure: town));
        SeatScout loaded = new(map, seat: s_seat, previous: JsonSerializer.Deserialize<SeatSightings>(JsonSerializer.Serialize(scout.Sightings)));
        Assert.Equal(PayOf(scout, structure: town), actual: PayOf(loaded, structure: town));
    });

    /// <summary>A line of a place out of sight comes from the last look at it, whatever happens there.</summary>
    [InstalledCreateFact]
    public Task NothingThatChangesUnderTheFogChangesTheView() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        map.SetFogEnabled(false);
        map.Players.SetDiplomaticRelation(s_seat, otherPlayer: s_enemy, relation: DiplomaticRelation.War);
        PlayerStructure[] all = [.. Enumerable.Range(0, count: map.StructureControl.Count).Select(index => map.StructureControl[index]).OfType<PlayerStructure>().Where(structure => structure.Player != s_seat && !structure.IsRazed)];
        City town = all.OfType<City>().First(city => city.Player == PlayerId.Independent && IsFar(city)), other = CitiesOf(map).First(city => city.Size != town.Size);
        PlayerStructure[] places = [town, First<Mine>(), First<Farm>(), First<PowerNode>(), all.OfType<ProductionPlace>().First(place => place is { MagicSphere: MagicSphere.None } and not Shipyard && IsFar(place)), all.OfType<ProductionPlace>().First(place => place.MagicSphere != MagicSphere.None && IsFar(place))];
        SeatScout scout = Watch(map);
        map.SetFogEnabled(true);
        SortedSet<int> numbers = [.. places.Select(place => scout.FindSite(PlaceOf(place))!.Number)];
        string[] facts = Read();
        Assert.All(places, place => Assert.Contains(facts, line => line.StartsWith($"P{scout.FindSite(PlaceOf(place))!.Number} ", comparisonType: StringComparison.Ordinal) && line.Contains(", pays ", comparisonType: StringComparison.Ordinal)));
        int size = town.Size;
        Change(() => town.SetResource(other.Resource), name: "size");
        Assert.NotEqual(size, actual: town.Size);
        Change(() => town.SetRace(other.Race == town.Race ? (town.Race + 1) % map.Races.Count : other.Race), name: "race");
        Change(() => town.SetWallType(town.WallType == (int)WallType.Stone ? (int)WallType.None : (int)WallType.Stone), name: "walls");
        foreach (PlayerCropStructure farm in places.OfType<PlayerCropStructure>())
        {
            Change(() => farm.SetCropCount(farm.GetCropCount() == 0 ? 3 : 0), name: "crops");
        }

        foreach (PlayerStructure place in places)
        {
            string kind = place.GetType().Name;
            Change(() => GiveSite(map, site: place, player: s_enemy), name: $"owner of {kind}");
            if (SeatUnits.FindArmy(map, location: PlaceOf(place)) is null)
            {
                Change(() => _ = RaiseAt(PlaceOf(place)), name: $"garrison of {kind}");
            }

            Change(() => place.SetRazed(true), name: $"ruin of {kind}");
        }

        // A record from before the field knows the kind of a mine and not the size of a town.
        SeatScout older = new(map, seat: s_seat, previous: SeatPack.Read(WithoutYield(SeatPack.Write(scout)), scout: new SeatScout(map, seat: s_seat)));
        Assert.Equal(PayOf(scout, structure: places[1]), actual: PayOf(older, structure: places[1]));
        Assert.Equal(", pay unknown", actual: PayOf(older, structure: town));
        string[] lines = [.. new SeatPlaces(older, land: new SeatLand(older)).ReadOthers(new SortedSet<int>(), hasFacts: true).Lines];
        int paying = Array.FindLastIndex(lines, static line => line.Contains(", pays ", comparisonType: StringComparison.Ordinal) && !line.Contains(", pays nothing", comparisonType: StringComparison.Ordinal)), unknown = Array.FindIndex(lines, static line => line.Contains(", pay unknown", comparisonType: StringComparison.Ordinal));
        Assert.InRange(paying, low: 0, high: unknown - 1);
        Assert.True(Array.FindLastIndex(lines, static line => line.Contains(", pay unknown", comparisonType: StringComparison.Ordinal)) < Array.FindIndex(lines, static line => line.Contains(", pays nothing", comparisonType: StringComparison.Ordinal)));
        Assert.DoesNotContain($"P{older.FindSite(PlaceOf(places[2]))!.Number} ", lines.First(static line => line.Contains(" pay nothing: ", comparisonType: StringComparison.Ordinal)));

        // The view and the lines of all places, also of the ones that find no room in it.
        string[] Read()
        {
            string[] view = Facts(scout);
            SeatPlaces known = new(scout, land: new SeatLand(scout));
            return [.. view, .. known.ReadTowns(numbers, hasFacts: true).Lines, .. known.ReadOthers(numbers, hasFacts: true).Lines];
        }

        void Change(Action act, string name)
        {
            act();
            string[] after = Read();
            Assert.True(facts.SequenceEqual(after), userMessage: $"{name}: {string.Join('\n', values: after.Except(facts))}");
        }

        static string WithoutYield(string packed)
        {
            using BinaryReader reader = new(new DeflateStream(new MemoryStream(Convert.FromBase64String(packed)), mode: CompressionMode.Decompress), encoding: Encoding.UTF8);
            _ = reader.ReadString();
            string json = reader.ReadString(), older = Regex.Replace(json, pattern: @",""yield"":\{[^}]*\}", replacement: "");
            Assert.NotEqual(json, actual: older);
            using MemoryStream ground = new(), bytes = new();
            reader.BaseStream.CopyTo(ground);
            using (BinaryWriter writer = new(new DeflateStream(bytes, compressionLevel: CompressionLevel.Fastest, leaveOpen: true), encoding: Encoding.UTF8))
            {
                writer.Write("an older kind");
                writer.Write(older);
                writer.Write(ground.ToArray());
            }

            return Convert.ToBase64String(bytes.ToArray());
        }

        ArmyHexSprite RaiseAt(MapCoordinate place)
        {
            ArmyHexSprite sprite = Raise(map, player: s_enemy, isConcealed: false);
            Put(map, sprite: sprite, place: place);
            return sprite;
        }

        T First<T>() where T : PlayerStructure => all.OfType<T>().First(IsFar);

        bool IsFar(PlayerStructure structure) => map.Players[s_seat].Armies.All(army => army.Location.MapLevel == structure.HexLevel && SeatScout.Distance(army.Location, second: PlaceOf(structure)) > 12);
    });

    private static string PayOf(StrategicMap map, PlayerStructure structure) => PayOf(Watch(map), structure: structure);

    private static string PayOf(SeatScout scout, PlayerStructure structure)
        => new SeatPlaces(scout, land: new SeatLand(scout)).PayText(scout.FindSite(PlaceOf(structure))!);

    private static bool CanCast(Hero hero) => hero.GetAbilityEnabled(AbilityId.SpellCasting);

    private static City Town(StrategicMap map, PlayerId player) => CitiesOf(map).First(city => city.Player == player);

    private static string LineOf(SeatScout scout, SeatSite site)
        => Assert.Single(Facts(scout), line => line.StartsWith($"P{site.Number} ", comparisonType: StringComparison.Ordinal));

    private static string WaitForNext(MainForm form, Rival rival, string previous)
    {
        RunUntilQuiet(form, () =>
        {
            CloseNotices(form);
            return rival.Status.Request is { } next && next != previous;
        });
        return rival.Status.Request!;
    }
}
