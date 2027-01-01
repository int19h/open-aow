using System.Text.Json;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Seats;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>A goal goes on day after day with the largest part of its group.</summary>
public sealed class SeatPlayGoalTests(ITestOutputHelper output) : SeatPlayTestBase(output)
{
    private static readonly PlayerId s_seat = PlayerId.Player1;
    private static readonly PlayerId s_enemy = PlayerId.Player10;

    [InstalledCreateFact]
    public Task AGoalGoesWithTheLargestPartOfItsGroup() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Army army = map.Players[s_seat].Armies[0];
        SeatUnit[] units = UnitsOf(army);
        Assert.Equal(5, actual: units.Length);
        SeatScout scout = Watch(map);
        string[] before = Facts(scout);
        Assert.Contains(before, static line => line.StartsWith("goals to choose A", comparisonType: StringComparison.Ordinal));
        Assert.Contains(before, line => line.StartsWith($"{SeatGroup.Of(army).Name} ", comparisonType: StringComparison.Ordinal) && line.EndsWith(", no order, stays here", comparisonType: StringComparison.Ordinal));
        SeatGoalOffer explore = Assert.Single(SeatView.Read(scout, play: 1, decision: 1).Offers.OfType<SeatGoalOffer>(), static offer => offer.Goal == SeatGoalKind.Explore);
        Assert.Equal(SeatProgress.Done(SeatText.GoalStands), actual: explore.Start(scout, units: units));
        string name = new SeatGroup(units).Name;
        Assert.DoesNotContain(Facts(scout), static line => line.Contains("stays here", comparisonType: StringComparison.Ordinal));
        Assert.Contains(Facts(scout), line => line.EndsWith($" with the goal explore goes on with each END, {name}.stop ends that", comparisonType: StringComparison.Ordinal));

        // An order for one of them leaves the goal with the others, and an order for most of them ends it.
        scout.Drop([units[4]]);
        Assert.Contains(Facts(scout), static line => line.EndsWith(", units 4 without an order stay here", comparisonType: StringComparison.Ordinal));
        Assert.Equal(units[..4], actual: Assert.Single(scout.Journeys).Group.Units);
        SeatSightings four = scout.Sightings;
        scout.Drop([units[1], units[2], units[3]]);
        Assert.Empty(scout.Journeys);

        // A split in the game itself: the three go on, and nobody stops.
        scout = new SeatScout(map, seat: s_seat, previous: JsonSerializer.Deserialize<SeatSightings>(JsonSerializer.Serialize(four)));
        ArmyHexSprite part = new(null) { Holder = map };
        part.Army.SetPlayer(s_seat);
        Assert.True(part.Army.AddUnit(army.Units.First(unit => unit.UnitId == units[3].Id)));
        Put(map, sprite: part, place: new SeatLand(scout).NeighborsOf(army.Location).First(field => SeatUnits.FindArmy(map, location: field) is null && part.Army.CanPlace(field.X, field.Y, mapLevel: 0)));
        string[] facts = Facts(scout);
        SeatJourney journey = Assert.Single(scout.Journeys);
        Assert.Equal((SeatGoalKind.Explore, army.Location), (journey.Goal!.Kind, journey.Place));
        Assert.Null(journey.StopReason);
        Assert.Equal(units[..3], actual: journey.Group.Units);
        _ = Assert.Single(facts, static line => line.Contains(" with the goal explore ", comparisonType: StringComparison.Ordinal));

        // The part comes back. The goal stays with the units that it has.
        Assert.True(army.AddUnit(part.Army.Units[0]));
        _ = Facts(scout);
        Assert.Equal(units[..3], actual: Assert.Single(scout.Journeys).Group.Units);
    });

    [InstalledCreateFact]
    public Task AGoalExploresDayAfterDayAndASaveInTheMiddleGoesOn() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        string explore = Assert.Single(rival.Status.Offers, static handle => handle.EndsWith(".explore", comparisonType: StringComparison.Ordinal));
        string start = SaveAs(form, rival: rival, name: "explore.oasg");
        MapCoordinate home = form.UI.Engine.StrategicMap.Players[s_seat].Armies[0].Location;
        (int breakCount, string end) = CompareBreaks(form, rival: rival, start: start, orders: $$"""{"offer":"{{explore}}","units":[1]},{"offer":"END"}""", strideOfFrames: 15);
        Assert.True(breakCount > 2, userMessage: $"{breakCount} breaks");
        Assert.Contains(SeatText.GoalStands, end);

        // The next day goes on without another order.
        StrategicMap map = form.UI.Engine.StrategicMap;
        Assert.Equal(2, actual: map.Day);
        MapCoordinate second = Assert.Single(form.SeatWatch!.Play!.Sightings.Journeys).Place;
        Assert.NotEqual(home, actual: second);
        string request = rival.WaitForRequest(form);
        Press(form, button: ResumeButton);
        rival.Send(form, reply: Reply(request, orders: EndReply));
        RunUntilQuiet(form, () => rival.Status.Request is { } next && next != request);
        Assert.NotEqual(second, actual: Assert.Single(form.SeatWatch.Play.Sightings.Journeys).Place);
    });

    // The stop is for a place that somebody took on the way, and not for the first look at the one who took it from the seat.
    [InstalledCreateFact]
    public Task AWayToALostPlaceGoesOnWhenTheSeatSeesItsNewOwner() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        MapCoordinate home = map.Players[s_seat].Armies[0].Location;
        PlayerStructure mine = Enumerable.Range(0, count: map.StructureControl.Count).Select(index => map.StructureControl[index]).OfType<PlayerStructure>().Where(static site => site is not City).MinBy(site => SeatScout.Distance(PlaceOf(site), second: home))!;
        PlayerId enemy = PlayerId.Player10;
        SeatScout scout = Watch(map);
        GiveSite(map, site: mine, player: s_seat);

        // An own mine is a place to go to and to hold, like an own town.
        SeatScout ownScout = Watch(map);
        int ownNumber = ownScout.FindSite(PlaceOf(mine))!.Number;
        string[] handles = [.. SeatView.Read(ownScout, play: 1, decision: 1).Offers.Select(static offer => offer.Handle)];
        Assert.Contains(handles, handle => handle.EndsWith($".go.P{ownNumber}", comparisonType: StringComparison.Ordinal));
        Assert.Contains(handles, handle => handle.EndsWith($".hold.P{ownNumber}", comparisonType: StringComparison.Ordinal));
        scout.Observe();
        GiveSite(map, site: mine, player: enemy);
        scout.Observe();
        int number = scout.FindSite(PlaceOf(mine))!.Number;
        Assert.Equal((null, map.Day), (scout.FindSite(number)!.Owner, scout.FindSite(number)!.LostDay));
        SeatTarget[] targets = [.. SeatView.Read(scout, play: 1, decision: 1).Offers.Select(static offer => offer is SeatGoOffer go ? go.Target : (offer as SeatGoalOffer)?.Target).OfType<SeatTarget>().Where(target => target.Site == number)];
        Assert.NotEmpty(targets);
        Assert.All(targets, static target => Assert.False(target.IsOwnerKnown));
    });

    [InstalledCreateFact]
    public Task AGoalTakesAPlaceAndStopsOnceADayWhenMoreStandInIt() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        City city = FaceTown(map);
        MapCoordinate place = PlaceOf(city);
        string save = SaveAs(form, rival: rival, name: "take.oasg");
        Load(form, save: save);
        string request = rival.WaitForRequest(form);
        string take = rival.Status.Offers.First(static handle => handle.Contains(".take.P", comparisonType: StringComparison.Ordinal));
        string town = take[(take.LastIndexOf('.') + 1)..];
        Assert.Equal(0, actual: SeatView.Read(Watch(form.UI.Engine.StrategicMap), play: 1, decision: 1).Offers.OfType<SeatGoalOffer>().First(static offer => offer.Goal == SeatGoalKind.Take).UnitCount);
        Assert.Contains(rival.Status.View, line => line.StartsWith($"{town} Town {city.GetName()} ", comparisonType: StringComparison.Ordinal));

        // Somebody enters the town after the seat agreed. The goal asks once and goes on with the next END.
        Press(form, button: ResumeButton);
        SeatScout scout = Watch(form.UI.Engine.StrategicMap);
        SeatUnit[] units = UnitsOf(scout.Player.Armies[0]);
        SeatSite site = scout.FindSite(place)!;
        scout.Keep(new SeatJourney { Group = new SeatGroup(units), Target = new SeatTarget(town, Place: site.Place, Site: site.Number), Place = scout.Player.Armies[0].Location, KnownArmies = scout.KnownArmies(), Goal = new SeatGoal(SeatGoalKind.Take, AgreedCount: -1) });
        SeatJourney journey = scout.Journeys[0];
        Assert.Equal("0 units stand in the place now.", actual: SeatGoals.FindStop(scout, journey: journey)?.Text);
        SeatGoals.Stop(scout, journey: journey, stop: new SeatStop(SeatStopKind.Other, Text: "A reason."));
        SeatJourney stopped = Assert.Single(scout.Journeys);
        Assert.Equal(("A reason.", 1), (stopped.StopReason, stopped.Goal!.StoppedDay));
        SeatJourney renewed = SeatGoals.Renew(SeatGoals.Agree(scout, journey: stopped));
        Assert.Equal((0, 1), (renewed.Goal!.AgreedCount, renewed.Goal.StoppedDay));
        Assert.Null(SeatGoals.FindStop(scout, journey: renewed));
        SeatGoals.Stop(scout, journey: renewed, stop: new SeatStop(SeatStopKind.Other, Text: "Again."));
        Assert.Equal((null, 1), (scout.Journeys[0].StopReason, scout.Journeys[0].WalkedDay));

        rival.Send(form, reply: Reply(request, orders: $$"""{"offer":"{{take}}"},{"offer":"END"}"""));
        RunUntilQuiet(form, () => rival.Status.Request is { } next && next != request);
        Assert.Equal(s_seat, actual: CitiesOf(form.UI.Engine.StrategicMap).First(found => PlaceOf(found) == place).Player);
        Assert.Empty(form.SeatWatch!.Play!.Sightings.Journeys);
    });

    [InstalledCreateFact]
    public Task AGoalFightsWhoIsInThePlaceOnceWhateverASaveInterrupts() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        City city = FaceTown(map);
        MapCoordinate place = PlaceOf(city);
        ArmyHexSprite guard = new(null) { Holder = map };
        guard.Army.SetPlayer(PlayerId.Independent);
        Assert.True(guard.Army.AddUnit(NewUnit(map, player: PlayerId.Independent, isWanted: static unit => unit.GetName() == "Orc Archer")));
        Put(map, sprite: guard, place: place);
        string start = SaveAs(form, rival: rival, name: "siege.oasg");
        Load(form, save: start);
        _ = rival.WaitForRequest(form);
        string take = rival.Status.Offers.First(static handle => handle.Contains(".take.P", comparisonType: StringComparison.Ordinal));
        int battleCount = new SeatScout(form.UI.Engine.StrategicMap, seat: s_seat).Battles().Count();
        (int breakCount, _) = CompareBreaks(form, rival: rival, start: start, orders: $$"""{"offer":"{{take}}"},{"offer":"END"}""", strideOfFrames: 2, endsWithBattle: true);
        Assert.True(breakCount > 4, userMessage: $"{breakCount} breaks");
        map = form.UI.Engine.StrategicMap;
        Assert.Equal(battleCount + 1, actual: new SeatScout(map, seat: s_seat).Battles().Count());
        Assert.Equal(s_seat, actual: CitiesOf(map).First(found => PlaceOf(found) == place).Player);
    });

    [InstalledCreateFact]
    public Task AProposalHasAYesAndANoWithTheFactsOfTheWindow() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Player seat = map.Players[s_seat];
        map.Players.SetDiplomaticRelation(s_seat, otherPlayer: s_enemy, relation: DiplomaticRelation.War);
        map.Players[s_enemy].SetGems(200);
        Press(form, button: ResumeButton);
        DiplomaticAction action = new(null) { Holder = map.Engine, Source = s_enemy, Target = s_seat, Proposal = new OfferPeace(Gold: 70) { Message = ["Let us rest."] } };
        map.SynchronizeBegin();
        action.ExecuteSend(new DiplomaticActionTokenEvent(null) { Holder = map.Engine, Action = action, Operation = DiplomaticOperation.Send });
        map.SynchronizeEnd();
        Run(form, count: 3);
        SeatScout scout = Watch(map);
        string line = Assert.Single(Facts(scout), static line => line.StartsWith('D') && line.Contains(".yes, ", comparisonType: StringComparison.Ordinal));
        Assert.Contains(", gives 70 gold. They say: Let us rest.", line);
        string yes = line[..line.IndexOf(',')];
        rival.Send(form, reply: Reply(request, orders: """{"offer":"S1.0"}"""));
        RunUntilQuiet(form, () => rival.Status.Request is { } next && next != request);
        request = rival.Status.Request!;
        int goldBefore = seat.Gems;
        Assert.Contains(yes, collection: rival.Status.Offers);
        rival.Send(form, reply: Reply(request, orders: $$"""{"offer":"{{yes}}"}"""));
        RunUntilQuiet(form, () => rival.Status.Request is { } next && next != request);
        Assert.Equal(goldBefore + 70, actual: seat.Gems);
        Assert.Equal(DiplomaticRelation.Peace, actual: map.Players.GetDiplomaticRelation(s_seat, otherPlayer: s_enemy));
        Assert.DoesNotContain(rival.Status.Offers, static offer => offer.StartsWith('D'));
    });
}
