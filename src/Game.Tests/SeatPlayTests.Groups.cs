using System.Text.Json;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Seats;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>A group is its units: the numbers of foreign armies, the journeys of own groups, and what a view says of both.</summary>
public sealed class SeatPlayGroupTests(ITestOutputHelper output) : SeatPlayTestBase(output)
{
    private static readonly PlayerId s_seat = PlayerId.Player1;
    private static readonly PlayerId s_enemy = PlayerId.Player2;

    [InstalledCreateFact]
    public Task TheNumberOfAForeignArmyGoesWithMostOfItsUnits() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        map.Players.SetDiplomaticRelation(s_seat, otherPlayer: s_enemy, relation: DiplomaticRelation.War);
        (_, _, MapCoordinate post, MapCoordinate away) = Outpost(map);

        // The fields in the order in which the seat looks at them.
        MapCoordinate[] places = [.. new SeatLand(Watch(map)).NeighborsOf(post).OrderBy(static place => place.Y).ThenBy(static place => place.X)];
        ArmyHexSprite parent = RaiseGroup(3);
        Put(map, sprite: parent, place: places[3]);
        SeatScout scout = Watch(map);
        int number = NumberAt(places[3]);

        // A part splits off to a field that comes first. The larger part keeps the number, and both armies are there.
        ArmyHexSprite part = Split(parent.Army.Units[0]);
        Put(map, sprite: part, place: places[0]);
        scout.Observe();
        int partNumber = NumberAt(places[0]);
        Assert.Equal(number, actual: NumberAt(places[3]));
        Assert.NotEqual(number, actual: partNumber);

        // A join and a split in one observation: the part takes a unit of a third army, and the parent gives one away.
        ArmyHexSprite third = RaiseGroup(3);
        Put(map, sprite: third, place: places[1]);
        scout.Observe();
        int thirdNumber = NumberAt(places[1]);
        ArmyHexSprite splinter = Split(third.Army.Units[0]);
        Assert.True(splinter.Army.AddUnit(part.Army.Units[0]));
        Put(map, sprite: splinter, place: places[0]);
        scout.Observe();
        Assert.Equal((number, thirdNumber), (NumberAt(places[3]), NumberAt(places[1])));
        Assert.Equal(partNumber, actual: NumberAt(places[0]));

        // Two armies swap their units. The numbers go with the units and not with the objects of the game.
        Troop[] parentUnits = [.. parent.Army.Units], thirdUnits = [.. third.Army.Units];
        Assert.True(parent.Army.AddUnit(thirdUnits[0]));
        Assert.All(parentUnits, unit => Assert.True(third.Army.AddUnit(unit)));
        Assert.All(thirdUnits[1..], unit => Assert.True(parent.Army.AddUnit(unit)));
        scout.Observe();
        Assert.Equal((thirdNumber, number), (NumberAt(places[3]), NumberAt(places[1])));
        Assert.Equal(scout.Contacts.Count, actual: scout.Contacts.DistinctBy(static contact => contact.Place).Count());

        // After a time out of sight the field tells more than the name of a hero.
        SeatSightings record = scout.Sightings;
        Hero guest = map.Players[s_enemy].Leader!;
        SeatContact known = scout.FindContact(number)!;
        SeatContactUnit hero = known.Units[0] with { Name = guest.GetName(), IsHero = true };
        SeatContact here = known with { IsSeen = false, SeenDay = 1, Units = [hero] }, elsewhere = known with { Number = 900, IsSeen = false, SeenDay = 3, Place = away, Units = [hero] };
        Assert.True(third.Army.AddUnit(guest));
        third.Army.Units.Where(unit => unit != guest).ToList().ForEach(unit => third.Army.RemoveChild(unit));
        scout = new SeatScout(map, seat: s_seat, previous: record with { Contacts = [.. record.Contacts.Where(contact => contact.Number != number), here, elsewhere] });
        scout.Observe();
        Assert.Equal(number, actual: NumberAt(places[1]));
        Assert.Equal(away, actual: scout.FindContact(900)!.Place);

        ArmyHexSprite RaiseGroup(int count)
        {
            ArmyHexSprite army = Raise(map, player: s_enemy, isConcealed: false);
            for (int i = 1; i < count; i++)
            {
                Assert.True(army.Army.AddUnit(NewUnit(map, player: s_enemy, isConcealed: false)));
            }

            return army;
        }

        ArmyHexSprite Split(Troop unit)
        {
            ArmyHexSprite army = new(null) { Holder = map };
            army.Army.SetPlayer(s_enemy);
            Assert.True(army.Army.AddUnit(unit));
            return army;
        }

        int NumberAt(MapCoordinate place) => Assert.Single(scout.Contacts, contact => contact.IsSeen && contact.Place == place).Number;
    });

    [InstalledCreateFact]
    public Task EachJourneyHasItsOwnLineAndStandsWhereItsUnitsAre() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        SeatScout scout = Watch(map);
        Army army = map.Players[s_seat].Armies[0];
        SeatUnit[] units = UnitsOf(army);
        SeatGroup first = new([units[0], units[2]]), second = new([units[1]]);
        scout.Keep(JourneyOf(first, name: "the north"));
        scout.Keep(JourneyOf(second, name: "the south"));
        SeatView view = SeatView.Read(scout, play: 1, decision: 1);
        SeatHaltOffer[] stops = [.. view.Offers.OfType<SeatHaltOffer>()];
        Assert.Equal([$"{first.Name}.stop", $"{second.Name}.stop"], stops.Select(static stop => stop.Handle));
        Assert.Contains(view.Lines, line => line.Contains($"on the way to the north, planned arrival day 4. {first.Name}.stop ends that", comparisonType: StringComparison.Ordinal));
        Assert.Contains(view.Lines, line => line.Contains($"on the way to the south, planned arrival day 4. {second.Name}.stop ends that", comparisonType: StringComparison.Ordinal));
        _ = stops[0].Start(scout, units: []);
        Assert.Same(second, actual: Assert.Single(scout.Journeys).Group);

        // A record from the middle of a walk has the field behind the units. The field of a journey always comes from its units.
        MapCoordinate behind = new SeatLand(scout).NeighborsOf(army.Location).First();
        SeatSightings record = scout.Sightings with { Journeys = [JourneyOf(first, name: "the north") with { Place = behind, IsUnderWay = true }, JourneyOf(second, name: "the south") with { Place = behind }] };
        SeatScout loaded = new(map, seat: s_seat, previous: JsonSerializer.Deserialize<SeatSightings>(JsonSerializer.Serialize(record)));
        Assert.Equal([army.Location, army.Location], loaded.Journeys.Select(static journey => journey.Place));
        loaded.RestWalkers();
        Assert.Contains(Facts(loaded), line => line.Contains($"{first.Name}.stop ends that", comparisonType: StringComparison.Ordinal));

        // The units go to another field without an order of the seat. Their lines, their handles and their goals go along.
        Put(map, sprite: army.FindArmyHexSprite()!, place: behind);
        string[] facts = Facts(loaded);
        Assert.Equal([behind, behind], loaded.Journeys.Select(static journey => journey.Place));
        Assert.All(new[] { first, second }, group => Assert.Contains(facts, line => line.Contains($"{group.Name}.stop ends that", comparisonType: StringComparison.Ordinal)));

        // A group in two armies is at the largest part, and its journey stops with that reason.
        ArmyHexSprite part = new(null) { Holder = map };
        part.Army.SetPlayer(s_seat);
        Assert.True(part.Army.AddUnit(army.Units.First(unit => unit.UnitId == units[0].Id)));
        Put(map, sprite: part, place: new SeatLand(loaded).NeighborsOf(behind).First(field => map.MapContainer[0].GetField(field.X, field.Y).FindNoneTransparentHexSprite<Structure>() is null && SeatUnits.FindArmy(map, location: field) is null && part.Army.CanPlace(field.X, field.Y, mapLevel: 0)));
        facts = Facts(loaded);
        Assert.Equal(SeatText.UnitsAreApart, actual: loaded.Journeys[0].StopReason);
        Assert.Contains(facts, static line => line.Contains(SeatText.UnitsAreApart, comparisonType: StringComparison.Ordinal));
        Assert.Null(loaded.Journeys[1].StopReason);

        // Without a living unit there is no journey.
        _ = army.RemoveChild(army.Units.First(unit => unit.UnitId == units[1].Id));
        loaded.Observe();
        Assert.Equal(first.Name, actual: Assert.Single(loaded.Journeys).Group.Name);

        SeatJourney JourneyOf(SeatGroup group, string name) => new() { Group = group, Target = new SeatTarget(name, Place: army.Location), Place = army.Location, ArrivalDay = 4, KnownArmies = scout.KnownArmies() };
    });

    [Fact]
    public void AGroupKeepsItsOwnList()
    {
        List<SeatUnit> units = [new SeatUnit(4, Name: "a"), new SeatUnit(7, Name: "b")];
        SeatGroup group = new(units);
        units.Clear();
        Assert.Equal([4, 7], group.Units.Select(static unit => unit.Id));
    }

    [InstalledCreateFact]
    public Task AJourneyOutlivesATakeOverInTheMiddleOfTheEndOfATurn() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        _ = form.UI.Engine.StrategicMap.ExploreArea(98, 100, mapLevel: 0, player: s_seat, range: 20);
        Load(form, save: SaveAs(form, rival: rival, name: "explored.oasg"));
        string request = rival.WaitForRequest(form);
        Press(form, button: ResumeButton);
        string way = rival.Status.View.Last(static line => line.StartsWith("A92.go.U", comparisonType: StringComparison.Ordinal) && !line.Contains(" today", comparisonType: StringComparison.Ordinal)).Split(' ')[0];
        SeatPlay play = form.SeatWatch!.Play!;
        rival.Send(form, reply: Reply(request, orders: $$"""{"offer":"{{way}}","units":[2]},{"offer":"END"}"""));
        RunUntilQuiet(form, () => rival.Status is { Day: 2, Request: not null });
        request = rival.Status.Request!;
        Assert.True(play.Sightings.Journeys.Count == 1, userMessage: string.Join('\n', values: rival.Status.View));
        MapCoordinate evening = play.Sightings.Journeys[0].Place;
        string[] view = [.. rival.Status.View];
        Assert.True(view.Count(static line => line.Contains(" on the way to the unknown land ", comparisonType: StringComparison.Ordinal)) == 1, userMessage: string.Join('\n', values: view));

        // The player takes over while the units walk, before and after a load. The seat still has its way, from the new field.
        rival.Send(form, reply: Reply(request, orders: EndReply));
        RunUntil(form, () => play.Sightings.Journeys is [{ IsUnderWay: true, Place: var place }] && place != evening);
        string save = rival.SavePath("walk.oasg");
        form.UI.Engine.SaveHsm(save, progress: null, profile: Formats.GameProfile.WorldMap);
        Check();
        Load(form, save: save);
        Check();

        void Check()
        {
            play = form.SeatWatch!.Play!;
            play.TakeOver();
            RunUntilQuiet(form, () => play.Stage == SeatStage.TakenOver);
            SeatJourney journey = Assert.Single(play.Sightings.Journeys);
            StrategicMap map = form.UI.Engine.StrategicMap;
            Assert.False(journey.IsUnderWay);
            Assert.NotEqual(evening, actual: journey.Place);
            Assert.Equal(new SeatScout(map, seat: s_seat).FindUnits(journey.Group.Units), actual: journey.Place);
            play.Resume();
            RunUntilQuiet(form, () => play.Stage == SeatStage.Waiting);
            _ = Assert.Single(play.Journal.OfType<SeatJournalEntry.Requested>().Last().View, line => line.Contains($"{journey.Group.Name}.stop ends that", comparisonType: StringComparison.Ordinal));
        }
    });

    [InstalledCreateFact]
    public Task AnOwnTownThatTheSeatNeverSawIsInTheView() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        SeatScout scout = Watch(map);
        City city = Enumerable.Range(0, count: map.StructureControl.Count).Select(index => map.StructureControl[index]).OfType<City>()
            .First(city => scout.FindSite(PlaceOf(city)) is null && SeatUnits.FindArmy(map, location: PlaceOf(city)) is null);
        GiveSite(map, site: city, player: s_seat);
        typeof(Structure).GetProperty(nameof(Structure.Fogged))!.SetValue(city, value: true);
        map.MapContainer.GetField(city.HexX, city.HexY, city.HexLevel).SetExplored(s_seat, isExplored: false);
        Assert.False(city.Owner.GetExplored(s_seat));
        string line = Assert.Single(Facts(scout), line => line.Contains($" City {city.GetName()} ", comparisonType: StringComparison.Ordinal));
        Assert.StartsWith($"S{scout.FindSite(PlaceOf(city))!.Number} ", line);
    });
}
