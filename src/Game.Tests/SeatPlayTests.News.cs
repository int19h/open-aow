using System.Globalization;
using System.Text.Json;
using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Seats;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;
using Aow.Game.World.Terrain;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>What the view tells besides the sightings: the news, the harm of a field, relations, carriers and names that stay.</summary>
public sealed class SeatPlayNewsTests(ITestOutputHelper output) : SeatPlayTestBase(output)
{
    private static readonly PlayerId s_seat = PlayerId.Player1;
    private static readonly PlayerId s_enemy = PlayerId.Player2;

    [InstalledCreateFact]
    public Task TheViewSaysWhatHarmsTheUnitsAndTheReceiptSaysWhatItCost() => RunAlone(static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Army army = map.Players[s_seat].Armies[0];
        (string handle, MapCoordinate place) = Enumerable.Range(1, count: HexGeometry.NeighborCount)
            .Select(number => (Number: number, Hex: HexGeometry.CenterHexNumberToHex(army.Location.X, army.Location.Y, hexNumber: number)))
            .Where(step => map.Engine.GamePack.FireControl.PlaceFire(step.Hex.X, step.Hex.Y, mapLevel: 0, fireType: FireType.Large) is not null)
            .Select(static step => ($"A92.{step.Number}", new MapCoordinate(step.Hex.X, Y: step.Hex.Y, MapLevel: 0))).First();
        SeatScout scout = Watch(map);
        string steps = Assert.Single(Facts(scout), static line => line.StartsWith("steps A92.", comparisonType: StringComparison.Ordinal));
        Assert.Matches($"{handle} [^;]*, Fire harms (all|units [0-9,]+)(;|$)", steps);

        // The words are the ones of the game for each of the pictures.
        MapObjectResource[] pictures = [new PoisonCloud.Resource(null) { Holder = map }, new Fire.Resource(null) { Holder = map }, new HolyGround.Resource(null) { Holder = map }, new UnholyGround.Resource(null) { Holder = map }, new PoisonPlant.Resource(null) { Holder = map }];
        Assert.Equal(pictures.Select(static picture => picture.ResourceEditName()), Enum.GetValues<FieldHazards>().Where(static hazard => hazard != FieldHazards.None).Select(SeatText.HazardName));

        Press(form, button: "Seat00Btn");
        rival.Send(form, reply: Reply(request, orders: $$"""{"offer":"{{handle}}"}"""));
        RunUntil(form, () =>
        {
            // The window with the harm belongs to the player.
            if (form.UI.ArmyEventDialog.ArmyEventWindow.Visible)
            {
                form.UI.ArmyEventDialog.CloseClick();
            }

            return rival.Status.Request is { } next && next != request;
        });
        Assert.Equal([SeatOrderState.Done], rival.States);
        Assert.Matches($"^Fire Damage at {place.X},{place.Y},0: .+ (-[0-9]+ HP|dead)", rival.Status.LastOrders[0].Reason);
        Assert.Contains(rival.Status.View, line => line.StartsWith("News: ", comparisonType: StringComparison.Ordinal) && line.Contains($"Fire Damage at {place.X},{place.Y},0", comparisonType: StringComparison.Ordinal));
        Assert.Contains(rival.Status.View, line => line.StartsWith("A92 ", comparisonType: StringComparison.Ordinal) && line.Contains(", Fire harms ", comparisonType: StringComparison.Ordinal));
    });

    [InstalledCreateFact]
    public Task TheNewsAreTheEventsThatTheGameShows() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        (ArmyHexSprite outpost, PlayerStructure site, MapCoordinate post, _) = Outpost(map);
        SeatScout scout = Watch(map);
        scout.MarkTold(SeatNews.Read(scout));
        Assert.Null(SeatNews.Read(scout).Text);
        string enemy = map.Players[s_enemy].GetName();
        map.SynchronizeBegin();

        // What happens out of sight gives no news: an army that burns under the fog, and one that hides in sight.
        ArmyHexSprite fogged = Raise(map, player: s_enemy, isConcealed: false);
        Put(map, sprite: fogged, place: FoggedField(map));
        fogged.Army.TriggerFireDamage();
        ArmyHexSprite hidden = Raise(map, player: s_enemy, isConcealed: true);
        MapCoordinate near = map.MapContainer[0].Fields.ToArray().First(field => IsFree(map, field: field, terrain: TerrainType.Grass) && outpost.Army.CanPlace(field.HexX, field.HexY, mapLevel: 0) && SeatScout.Distance(field.MapCoordinate, second: post) == 3).MapCoordinate;
        Put(map, sprite: hidden, place: near);
        Assert.True(hidden.Army.FullyConcealed);
        hidden.Army.TriggerFireDamage();
        Assert.Null(SeatNews.Read(scout).Text);

        // A capture in sight, harm to an own army, and a war. The war comes first and the capture of the others last.
        GiveSite(map, site: site, player: PlayerId.Independent);
        site.SetPlayer(s_enemy);
        outpost.Army.TriggerFireDamage();
        Player rivalPlayer = map.Players[s_enemy];
        new DeclareWar().Sent(rivalPlayer.CreateDiplomaticAction(new DeclareWar(), target: s_seat, other: null)!);
        map.SynchronizeEnd();
        string news = SeatNews.Read(scout).Text!;
        string capture = $"{site.EditName()} captured ({enemy}) at {SeatView.PlaceText(PlaceOf(site))}";
        Assert.Matches($"^News: War: {enemy} to you; Fire Damage at {SeatView.PlaceText(post)}: .*; {System.Text.RegularExpressions.Regex.Escape(capture)}\\.$", news);
        Assert.Contains(news, collection: SeatView.Read(scout, play: 1, decision: 1).Lines);

        // A view tells each of them once, also after a load.
        scout.MarkTold(SeatNews.Read(scout));
        Assert.Null(SeatNews.Read(scout).Text);
        Assert.Null(SeatNews.Read(new SeatScout(map, seat: s_seat, previous: JsonSerializer.Deserialize<SeatSightings>(JsonSerializer.Serialize(scout.Sightings))!)).Text);

        // A long list ends with a count.
        map.SynchronizeBegin();
        for (int i = 0; i < 20; i++)
        {
            LocationTextEventLog log = new(null, holder: map) { Player = s_enemy, Text = string.Create(CultureInfo.InvariantCulture, handler: $"Event {i}") };
            map.Players[s_seat].EventLogbook.AddEvent(log);
        }

        map.SynchronizeEnd();
        string line = SeatNews.Read(scout).Text!;
        Assert.EndsWith($"Event 11 ({enemy}); 8 more in the next view.", line);

        // What the line had no room for comes in the next view, also after a load. A view without an answer told nothing.
        SeatScout loaded = new(map, seat: s_seat, previous: JsonSerializer.Deserialize<SeatSightings>(JsonSerializer.Serialize(scout.Sightings))!);
        Assert.Equal(line, actual: SeatNews.Read(loaded).Text);
        loaded.MarkTold(SeatNews.Read(loaded));
        loaded = new(map, seat: s_seat, previous: JsonSerializer.Deserialize<SeatSightings>(JsonSerializer.Serialize(loaded.Sightings))!);
        string rest = SeatNews.Read(loaded).Text!;
        Assert.Equal(Enumerable.Range(12, count: 8).Select(number => $"Event {number} ({enemy})"), rest["News: ".Length..^1].Split("; "));
        loaded.MarkTold(SeatNews.Read(loaded));
        Assert.Null(SeatNews.Read(loaded).Text);

        // After three days an event that no answered view showed is no news anymore.
        map.Day += 3;
        Assert.Equal(line, actual: SeatNews.Read(scout).Text);
        map.Day++;
        Assert.Null(SeatNews.Read(scout).Text);
    });

    [InstalledCreateFact]
    public Task TheViewWarnsBeforeUnpaidUnitsDesert() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        Press(form, button: TakeOverButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Player player = map.Players[s_seat];
        SeatScout scout = Watch(map);
        player.SetArmyUpkeep(player.Income + 10);
        foreach ((int gold, string end) in new[] { (160, " The upkeep is 10 gold a day above the income."), (35, " and the gold pays it for 3 more days."), (9, " units with low morale desert. The first paid day ends that.") })
        {
            player.SetGems(gold);
            Assert.EndsWith(end, Assert.Single(Facts(scout), static line => line.StartsWith("Day 1 gold ", comparisonType: StringComparison.Ordinal)).Split(" To dismiss")[0]);
        }

        // The units that the seat builds cost their upkeep once they are ready.
        player.SetGems(5_000);
        player.SetArmyUpkeep(player.Income - 1);
        Assert.EndsWith(". After the upkeep 1 gold a day stay.", HeadLine());
        City town = CitiesOf(map).First(static city => city.Player == s_seat);
        ProductionControl production = town.Production;
        SeatBuildOffer build = SeatView.Read(scout, play: 1, decision: 1).Offers.OfType<SeatBuildOffer>().First(offer => offer.Place == PlaceOf(town));
        int upkeep = production.UnitProductionGoldUpkeep(build.Slot);
        Assert.Equal(SeatOrderState.Done, actual: Carry(form, scout: scout, offer: build).State);
        player.SetArmyUpkeep(player.Income - 1);
        Assert.EndsWith($". After the upkeep 1 gold a day stay, and {1 - upkeep} once the units that you build now are ready.", HeadLine());
        player.SetArmyUpkeep(1);
        Assert.EndsWith($" mana {player.MagicControl.Mana}", HeadLine());
        string HeadLine() => Assert.Single(Facts(scout), static line => line.StartsWith("Day 1 gold ", comparisonType: StringComparison.Ordinal));

        Assert.DoesNotContain(Facts(scout), static line => line.Contains("near desertion", comparisonType: StringComparison.Ordinal));
        player.Armies[0].Units[1].MoraleValue = 40;
        player.Armies[0].Units[3].MoraleValue = 40;
        Assert.Contains(Facts(scout), static line => line.Contains(", units 1,3 near desertion by low morale", comparisonType: StringComparison.Ordinal));
    });

    [InstalledCreateFact]
    public Task AnUnseenFieldThatAnEnemyCrossesInOneDayCounts() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        SeatScout scout = Watch(map);
        MapCoordinate place = map.Players[s_seat].Armies[0].Location;
        HexNumberWalkData walk = new(place.X, place.Y, radius: 0);
        while (walk.Radius <= 8)
        {
            if (walk.X >= 0 && walk.Y >= 0 && walk.X < map.MapContainer.Width && walk.Y < map.MapContainer.Height)
            {
                map.MapContainer.GetField(walk.X, walk.Y, place.MapLevel).SetFogCount(walk.Radius == 8 ? 0 : 1);
            }

            walk.Advance();
        }

        // Grass costs 4 of the 26 points of a unit, so an army 8 steps away can stand beside this one tonight.
        Assert.Contains(Facts(scout), line => line.StartsWith("A", comparisonType: StringComparison.Ordinal) && line.Contains(" 0 Leader ", comparisonType: StringComparison.Ordinal) && line.Contains(", unseen ", comparisonType: StringComparison.Ordinal));
    });

    [InstalledCreateFact]
    public Task ALostPlaceStaysInTheViewWithoutItsNewOwner() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        map.Players.SetDiplomaticRelation(s_seat, otherPlayer: s_enemy, relation: DiplomaticRelation.War);
        (ArmyHexSprite outpost, PlayerStructure site, MapCoordinate post, MapCoordinate away) = Outpost(map);
        GiveSite(map, site: site, player: s_seat);
        SeatScout scout = Watch(map);
        string name = $"P{scout.FindSite(PlaceOf(site))!.Number}";

        // Without the removal the old field still has the army, and it meets the new owner.
        map.Remove(outpost);
        Put(map, sprite: outpost, place: away);
        Assert.Contains(Facts(scout), line => line.StartsWith("Your sites that pay nothing: ", comparisonType: StringComparison.Ordinal) && line.Contains($"{name} ", comparisonType: StringComparison.Ordinal));

        map.Day = 2;
        GiveSite(map, site: site, player: s_enemy);
        Assert.True(map.FoggedForPlayer(site.HexX, site.HexY, mapLevel: site.HexLevel, player: s_seat));
        string[] lost = Facts(scout);
        string line = Assert.Single(lost, line => line.StartsWith($"{name} ", comparisonType: StringComparison.Ordinal));
        Assert.Contains("you lost it on day 2, owner unknown, last seen day 1, army unknown", line);
        Assert.DoesNotContain(lost, static line => line.StartsWith("Your sites that pay nothing: ", comparisonType: StringComparison.Ordinal));
        GiveSite(map, site: site, player: PlayerId.Player3);
        Assert.Equal(lost, actual: Facts(scout));

        Put(map, sprite: outpost, place: post);
        string found = Assert.Single(Facts(scout), line => line.StartsWith($"{name} ", comparisonType: StringComparison.Ordinal));
        Assert.Contains($"{map.Players[PlayerId.Player3].GetName()} (", found);
        Assert.DoesNotContain("lost it", found);
    });

    [InstalledCreateFact]
    public Task TheViewSaysTheRelationAndAnAttackSaysThatThereIsNoWarYet() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        (_, PlayerStructure site, MapCoordinate post, _) = Outpost(map);
        GiveSite(map, site: site, player: s_enemy);
        MapCoordinate beside = new SeatLand(Watch(map)).NeighborsOf(post).First();
        Put(map, sprite: Raise(map, player: s_enemy, isConcealed: false), place: beside);
        string enemy = map.Players[s_enemy].GetName();
        SeatScout scout = Watch(map);
        foreach ((DiplomaticRelation relation, string word, bool hasAttack) in new[] { (DiplomaticRelation.Unknown, "no relation yet", true), (DiplomaticRelation.War, "war", true), (DiplomaticRelation.Peace, "peace", false), (DiplomaticRelation.Alliance, "alliance", false) })
        {
            map.Players.SetDiplomaticRelation(s_seat, otherPlayer: s_enemy, relation: relation);
            string[] facts = Facts(scout);
            // An ally shares its sight, so more of its armies can be in the list.
            string army = $"E{scout.Contacts.Single(contact => contact.Place == beside).Number}";
            Assert.Contains(facts, line => line.StartsWith($"{army} ", comparisonType: StringComparison.Ordinal) && line.Contains($" {enemy} ({word}) ", comparisonType: StringComparison.Ordinal));
            Assert.Equal(hasAttack, actual: facts.Any(line => line.StartsWith('P') && line.Contains($" {enemy} ({word}), ", comparisonType: StringComparison.Ordinal)));
            string[] attacks = [.. facts.Where(line => line.Contains($".attack.{army} today, cost ", comparisonType: StringComparison.Ordinal))];
            Assert.Equal(hasAttack, actual: attacks.Length != 0);
            Assert.Equal(relation == DiplomaticRelation.Unknown, actual: attacks.Any(line => line.Contains($"no war with {enemy} yet", comparisonType: StringComparison.Ordinal)));
        }
    });

    [InstalledCreateFact]
    public Task TheViewSaysWhereTheCursorShowsATalk() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        typeof(GameMap).GetProperty(nameof(GameMap.FogEnabled))!.SetValue(map, value: false);
        map.ExplorationEnabled = false;
        SeatScout scout = Watch(map);
        SeatSite[] towns = [.. scout.Sites.Where(static site => site is { Kind: SeatSiteKind.Town, Owner: 0 } && !site.IsRazed).Where(site => !site.Fields.Any(HidesSomebody))];
        SeatContact[] armies = [.. scout.Contacts.Where(static contact => contact.Player == 0).Where(contact => !HidesSomebody(contact.Place) && !scout.Sites.Any(site => site.IsGuarded && site.Fields.Contains(contact.Place)))];
        Assert.All(towns, town => Assert.Equal(HasTalk(town.Place), actual: town.WouldTalk));
        Assert.All(armies, army => Assert.Equal(HasTalk(army.Place), actual: army.WouldTalk));
        Assert.Contains(towns, static town => town.WouldTalk);
        Assert.Contains(towns, static town => !town.WouldTalk);
        Assert.NotEmpty(armies);

        bool HasTalk(MapCoordinate place) => map.MapContainer.GetField(place.X, place.Y, place.MapLevel).GetMoveAction(s_seat) == MoveAction.Negotiate;

        bool HidesSomebody(MapCoordinate place) => SeatUnits.FindArmy(map, location: place) is { Army.ConcealedUnits.IsEmpty: false };
    });

    [InstalledCreateFact]
    public Task AnOrderNeedsTheShipThatCarriesTheUnits() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        _ = map.ExploreArea(64, 64, mapLevel: 0, player: s_seat, range: 90);
        ArmyHexSprite sprite = new(null) { Holder = map };
        sprite.Army.SetPlayer(s_seat);
        Assert.True(sprite.Army.AddUnit(NewUnit(map, player: s_seat, isWanted: static unit => unit.IsTransporter() && unit.MoveTypes.Contains(MoveTypes.Swimming) && !unit.MoveTypes.Contains(MoveTypes.Flying))));
        Assert.True(sprite.Army.AddUnit(NewUnit(map, player: s_seat, isWanted: static unit => unit.MoveTypes == MoveTypes.Walking)));
        MapField start = map.MapContainer[0].Fields.ToArray().First(field => IsFree(map, field: field, terrain: TerrainType.Water)
            && Enumerable.Range(1, count: HexGeometry.NeighborCount).All(number => HexGeometry.CenterHexNumberToHex(field.HexX, field.HexY, hexNumber: number) is var (x, y) && map.MapContainer[0].GetField(x, y).TryGetTerrain() == TerrainType.Water));
        Put(map, sprite: sprite, place: start.MapCoordinate);
        SeatScout scout = Watch(map);
        SeatView view = SeatView.Read(scout, play: 1, decision: 1);
        SeatUnit[] units = UnitsOf(sprite.Army);
        string ship = units[0].Name;
        // The line of a goal names no way. Each end of a turn finds one.
        SeatOffer[] offers = [.. view.Offers.Where(offer => offer is not SeatGoalOffer && offer.Units.SequenceEqual(units))];
        SeatOffer[] journeys = [.. offers.OfType<SeatGoOffer>()];
        Assert.NotEmpty(journeys);
        Assert.All(offers, offer =>
        {
            string line = view.Lines.First(line => line.Contains($"{offer.Handle} ", comparisonType: StringComparison.Ordinal));
            Assert.Contains(", needs unit 0 along", line);
            Assert.Null(offer.Refusal(scout, units: units));
            Assert.Equal($"Unit 0 {ship} has to come along. It carries these units there.", offer.Refusal(scout, units: [units[1]]));
            Assert.Equal($"Unit 0 {ship} carries the units that stay, so it does not go without them.", offer.Refusal(scout, units: [units[0]]));
        });
    });

    [InstalledCreateFact]
    public Task APassageIsInUseWhenTheSeatKnowsBothEnds() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        SeatScout scout = Watch(map);
        Cave cave = Enumerable.Range(0, count: map.StructureControl.Count).Select(index => map.StructureControl[index]).OfType<Cave>()
            .First(cave => cave.HexLevel == 0 && !map.MapContainer[0].GetField(cave.HexX, cave.HexY).GetExplored(s_seat) && !map.MapContainer[1].GetField(cave.HexX, cave.HexY).GetExplored(s_seat));
        FieldLink link = Assert.Single(((IFieldLink)cave).Links);
        _ = map.ExploreArea(link.Source.X, link.Source.Y, mapLevel: link.Source.MapLevel, player: s_seat, range: 2);
        scout.Observe();
        Assert.NotNull(scout.FindSite(link.Source));
        Assert.DoesNotContain(link, collection: scout.Links);
        _ = map.ExploreArea(link.Target.X, link.Target.Y, mapLevel: link.Target.MapLevel, player: s_seat, range: 2);
        scout.Observe();
        Assert.False(scout.IsSeen(link.Source));
        Assert.Contains(link, collection: scout.Links);
    });

    [InstalledCreateFact]
    public Task AnArmyThatJoinsAnotherInSightLeavesNoGhostAndOldSightingsGo() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        map.Players.SetDiplomaticRelation(s_seat, otherPlayer: s_enemy, relation: DiplomaticRelation.War);
        (ArmyHexSprite outpost, PlayerStructure site, MapCoordinate post, MapCoordinate away) = Outpost(map);
        GiveSite(map, site: site, player: s_enemy);
        ArmyHexSprite guard = Raise(map, player: s_enemy, isConcealed: false), first = Raise(map, player: s_enemy, isConcealed: false), second = Raise(map, player: s_enemy, isConcealed: false);
        MapCoordinate[] places = [.. new SeatLand(Watch(map)).NeighborsOf(post).Where(field => !SeatUnits.IsTaken(Watch(map), place: field)).Take(2)];
        Put(map, sprite: guard, place: PlaceOf(site));
        Put(map, sprite: first, place: places[0]);
        Put(map, sprite: second, place: places[1]);
        SeatScout scout = Watch(map);
        Assert.Equal(3, Armies().Length);

        // The second army walks onto the first one, and the player sees one army with the units of both.
        Troop walker = second.Army.Units[0];
        Assert.True(first.Army.AddUnit(walker));
        scout.Observe();
        string[] joined = Armies();
        Assert.Equal(2, joined.Length);
        Assert.DoesNotContain(joined, static line => line.Contains("went away", comparisonType: StringComparison.Ordinal));
        Assert.Contains(joined, static line => line.Contains(": 2 ", comparisonType: StringComparison.Ordinal));

        // Out of sight the army on open land stays for 14 days, and the guard stays until somebody looks.
        Put(map, sprite: outpost, place: away);
        map.Day = 15;
        Assert.Equal(2, Armies().Length);
        map.Day = 16;
        Assert.Contains(SeatView.PlaceText(PlaceOf(site)), Assert.Single(Armies()));
        Assert.Contains(Facts(scout), static line => line.Contains("inside on day 1", comparisonType: StringComparison.Ordinal));

        string[] Armies() => [.. Facts(scout).Where(line => line.StartsWith('E') && line.Contains($" {map.Players[s_enemy].GetName()} (war) ", comparisonType: StringComparison.Ordinal))];
    });

    [InstalledCreateFact]
    public Task TheNamesOfOwnArmiesAndTownsStay() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        (ArmyHexSprite first, _, MapCoordinate post, MapCoordinate away) = Outpost(map);
        ArmyHexSprite second = Raise(map, player: s_seat, isConcealed: false);
        Put(map, sprite: second, place: away);
        SeatScout scout = Watch(map);
        string name = NameAt(away);
        Assert.NotEqual(name, actual: NameAt(post));

        // Another army falls, and a younger unit joins. Neither changes the name.
        first.Dispose();
        Assert.Equal(name, actual: NameAt(away));
        Assert.True(second.Army.AddUnit(NewUnit(map, player: s_seat, isConcealed: false)));
        Assert.Equal(name, actual: NameAt(away));

        // The oldest unit falls. The news tell the new name once, and only after the seat had the old one.
        scout.MarkTold(SeatNews.Read(scout));
        Assert.Null(SeatNews.Read(scout).Text);
        _ = second.Army.RemoveChild(second.Army.Units.MinBy(static unit => unit.UnitId)!);
        string newName = NameAt(away);
        Assert.NotEqual(name, actual: newName);
        Assert.Equal($"News: {name} is now {newName}.", SeatNews.Read(scout).Text);
        scout.MarkTold(SeatNews.Read(scout));
        Assert.Null(SeatNews.Read(scout).Text);
        string town = Assert.Single(Facts(scout), static line => line.Contains(" City Toadwood ", comparisonType: StringComparison.Ordinal));
        Assert.StartsWith($"S{scout.FindSite(new MapCoordinate(98, Y: 100, MapLevel: 0))!.Number} ", town);

        string NameAt(MapCoordinate place) => Assert.Single(Facts(scout), line => line.StartsWith('A') && line.Contains($" {SeatView.PlaceText(place)} 0 ", comparisonType: StringComparison.Ordinal)).Split(' ')[0];
    });

    [InstalledCreateFact]
    public Task AnOwnTownSaysWhoCanReachItAndAPlaceSaysThatNothingIsLeft() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        SeatScout scout = Watch(map);
        string town = Assert.Single(Facts(scout), static line => line.StartsWith("S3 ", comparisonType: StringComparison.Ordinal));
        Assert.Contains(", reach E1", town);

        // A journey names places that nobody goes to anymore: a searched ruin of the record and a razed town.
        Army army = map.Players[s_seat].Armies[0];
        ExplorationSite ruin = Structures().OfType<ExplorationSite>().First(static ruin => ruin.HexLevel == 0);
        _ = map.ExploreArea(ruin.HexX, ruin.HexY, mapLevel: 0, player: s_seat, range: 2);
        scout.Observe();
        int ruinNumber = scout.FindSite(PlaceOf(ruin))!.Number;
        SeatSightings record = scout.Sightings;
        SeatScout next = new(map, seat: s_seat, previous: record with { Sites = [.. record.Sites.Select(site => site.Number == ruinNumber ? site with { IsSearched = true } : site)] });
        Assert.Contains(", searched", LineOf(next, number: ruinNumber, name: "a ruin", place: PlaceOf(ruin)));

        typeof(GameMap).GetProperty(nameof(GameMap.FogEnabled))!.SetValue(map, value: false);
        map.ExplorationEnabled = false;
        City city = Structures().OfType<City>().First(static city => city.Player == PlayerId.Independent);
        map.Day = 0;
        city.SetRazed(true);
        map.Day = 1;
        scout.Observe();
        Assert.Contains(", razed", LineOf(scout, number: scout.FindSite(PlaceOf(city))!.Number, name: "a town", place: PlaceOf(city)));

        IEnumerable<Structure> Structures() => Enumerable.Range(0, count: map.StructureControl.Count).Select(index => map.StructureControl[index]!);

        static MapCoordinate PlaceOf(Structure structure) => new(structure.HexX, Y: structure.HexY, MapLevel: structure.HexLevel);

        string LineOf(SeatScout scout, int number, string name, MapCoordinate place)
        {
            scout.Keep(new SeatJourney { Group = new SeatGroup(UnitsOf(army)), Target = new SeatTarget(name, Place: place, Site: number), Place = army.Location, KnownArmies = scout.KnownArmies() });
            return Assert.Single(Facts(scout), line => line.StartsWith($"P{number} ", comparisonType: StringComparison.Ordinal));
        }
    });
}
