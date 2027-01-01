using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Seats;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>The talk with independents that are ready to join.</summary>
public sealed class SeatPlayTalkTests(ITestOutputHelper output) : SeatPlayTestBase(output)
{
    private static readonly PlayerId s_seat = PlayerId.Player1;

    [InstalledCreateFact]
    public Task ATalkSaysThePriceOfTheWindowAndAHiddenUnitChangesItOnlyThere() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        Press(form, button: TakeOverButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        (ArmyHexSprite outpost, ArmyHexSprite talkers) = RaiseTalkers(map);
        Player player = map.Players[s_seat];
        SeatScout scout = Watch(map);
        string name = SeatGroup.Of(outpost.Army).Name;
        string[] facts = Facts(scout);
        SeatTalkOffer offer = FindOffer()!;
        int price = talkers.Army.JoinAmount(s_seat, units: talkers.Army.GetJoinUnits(s_seat));
        Assert.True(price > 0);
        Assert.Equal(price, actual: offer.Parley.Gold);
        string enemy = offer.Parley.Name;
        Assert.Contains(facts, line => line.StartsWith($"{enemy} ", comparisonType: StringComparison.Ordinal) && line.Contains($", ready to talk for {price} gold: 2 ", comparisonType: StringComparison.Ordinal));
        Assert.Contains(facts, line => line.StartsWith($"{name}.talk.{enemy} today, cost ", comparisonType: StringComparison.Ordinal) && line.EndsWith($", {price} gold, joins: 2 {talkers.Army.Units[0].GetName()}", comparisonType: StringComparison.Ordinal));

        // A seat that cannot pay has no offer, and it reads what it has to save.
        int gold = player.Gems;
        player.SetGems(price - 1);
        Assert.Null(FindOffer());
        Assert.Contains($"{price} gold", offer.Refusal(scout, units: offer.Units));
        Assert.Contains(Facts(scout), line => line.Contains($", ready to talk for {price} gold: ", comparisonType: StringComparison.Ordinal));
        player.SetGems(gold);

        // A hidden unit changes nothing in the view. The window has the other price, and nobody pays.
        Unit hidden = NewUnit(map, player: PlayerId.Independent, isWanted: unit => unit.GetName() == talkers.Army.Units[0].GetName());
        Assert.True(hidden.ExpandAbility(AbilityId.Invisibility));
        Assert.True(talkers.Army.AddUnit(hidden));
        Assert.False(talkers.Army.ConcealedUnits.IsEmpty);
        Assert.Equal(facts, actual: Facts(scout));
        int fullPrice = talkers.Army.JoinAmount(s_seat, units: talkers.Army.GetJoinUnits(s_seat));
        Assert.True(fullPrice > price);
        player.SetGems(fullPrice);
        SeatProgress progress = Talk(offer);
        Assert.Equal((SeatOrderState.Stopped, $"They ask for {fullPrice} gold, and the order was for {price}. Nobody paid."), (progress.State, progress.Reason));
        Assert.Equal(fullPrice, actual: player.Gems);

        // From then on the seat knows the price of this day, also after a load.
        scout = new SeatScout(map, seat: s_seat, previous: scout.Sightings);
        scout.Observe();
        offer = FindOffer()!;
        Assert.Equal(fullPrice, actual: offer.Parley.Gold);

        // The units stand beside the army now and see the third one. An order of a view that named only two pays the same.
        Assert.Equal(3, actual: offer.Parley.Joiners.Count);
        offer = new SeatTalkOffer(offer.Handle, subject: offer.Subject, parley: offer.Parley with { Joiners = [.. offer.Parley.Joiners.Where(unit => unit.Id != hidden.UnitId)] }, units: offer.Units);
        progress = Talk(offer);
        Assert.Equal(SeatOrderState.Done, actual: progress.State);
        Assert.StartsWith("Joined: ", progress.Reason);
        Assert.Equal(0, actual: player.Gems);
        Assert.Equal(s_seat, actual: hidden.Player);

        // The receipt names all three who came.
        Assert.Equal(3, actual: progress.Reason!.Split(hidden.GetName()).Length - 1);

        SeatTalkOffer? FindOffer() => SeatView.Read(scout, play: 1, decision: 1).Offers.OfType<SeatTalkOffer>().SingleOrDefault(offer => offer.Subject == name);

        SeatProgress Talk(SeatTalkOffer offer)
        {
            SeatProgress start = offer.Start(scout, units: offer.Units);
            return start.State == SeatOrderState.Running ? WalkOn(form, scout: scout) : start;
        }
    });

    [InstalledCreateFact]
    public Task AnArmyJoinsAndIsPaidOnce() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        (ArmyHexSprite outpost, _) = RaiseTalkers(map);
        map.Players[s_seat].SetGems(5_000);
        CheckTalk(form, rival: rival, name: SeatGroup.Of(outpost.Army).Name, target: "E");
    });

    [InstalledCreateFact]
    public Task ATownJoinsAndIsPaidOnce() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        map.Players[s_seat].SetGems(5_000);
        ArmyHexSprite outpost = Raise(map, player: s_seat, isConcealed: false);
        (City city, MapCoordinate post) = TalkingTown(map, outpost: outpost, distance: 3, isWanted: static price => price > 0);
        Put(map, sprite: outpost, place: post);
        MapCoordinate place = PlaceOf(city);
        Assert.Equal(city.JoinAmount(s_seat), actual: Watch(map).FindTerms(Watch(map).FindSite(PlaceOf(city))!)!.Gold);
        CheckTalk(form, rival: rival, name: SeatGroup.Of(outpost.Army).Name, target: "P");
        Assert.Equal(s_seat, actual: form.UI.Engine.StrategicMap.MapContainer.GetField(place.X, place.Y, place.MapLevel).FindNoneTransparentHexSprite<City>()!.Player);
    });

    [InstalledCreateFact]
    public Task ATownWithAHiddenGuardWhoDoesNotJoinEndsTheTalkForTheDay() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        Press(form, button: TakeOverButton);
        StrategicMap map = form.UI.Engine.StrategicMap;
        map.Players[s_seat].SetGems(5_000);
        ArmyHexSprite outpost = Raise(map, player: s_seat, isConcealed: false);
        (City city, MapCoordinate post) = TalkingTown(map, outpost: outpost, distance: 2, isWanted: static _ => true, isLarge: true);
        Put(map, sprite: outpost, place: post);
        SeatScout scout = Watch(map);
        string[] facts = Facts(scout);

        // An army beside a hidden unit detects it, so the guard stands on another field of a large town.
        MapCoordinate[] fields = [.. scout.FindSite(PlaceOf(city))!.Fields];
        Assert.Contains(fields, field => SeatScout.Distance(field, second: post) == 1);
        MapCoordinate back = fields.First(field => SeatScout.Distance(field, second: post) > 1 && SeatUnits.FindArmy(map, location: field) is null);
        ArmyHexSprite guard = new(null) { Holder = map };
        guard.Army.SetPlayer(PlayerId.Independent);
        Unit stranger = NewUnit(map, player: PlayerId.Independent, isWanted: static unit => unit.MoveTypes.Contains(MoveTypes.Walking) && !unit.CanJoin(s_seat));
        Assert.True(stranger.ExpandAbility(AbilityId.Invisibility));
        Assert.True(guard.Army.AddUnit(stranger));
        Put(map, sprite: guard, place: back);
        Assert.True(guard.Army.FullyConcealed);
        Assert.Null(city.JoinAmount(s_seat));
        Assert.Equal(facts, actual: Facts(scout));

        string name = SeatGroup.Of(outpost.Army).Name;
        SeatTalkOffer offer = SeatView.Read(scout, play: 1, decision: 1).Offers.OfType<SeatTalkOffer>().First(offer => offer.Subject == name && offer.Parley.Site is not null);
        Assert.Equal(SeatProgress.Refused(SeatText.NobodyTalks), actual: offer.Start(scout, units: offer.Units));
        Assert.Equal(5_000, actual: map.Players[s_seat].Gems);
        string line = Assert.Single(Facts(scout), line => line.StartsWith($"P{scout.FindSite(PlaceOf(city))!.Number} ", comparisonType: StringComparison.Ordinal));
        Assert.Contains(", refused to talk today", line);
        Assert.DoesNotContain(SeatView.Read(scout, play: 1, decision: 1).Offers.OfType<SeatTalkOffer>(), offer => offer.Subject == name && offer.Parley.Site is not null);
    });

    // Goes on with an order whose first command waits for the game.
    private static SeatProgress WalkOn(MainForm form, SeatScout scout)
    {
        Run(form, count: 1);
        RunUntil(form, () => !scout.Player.IsBusy);
        return Walk(form, scout: scout, errand: scout.Errand!);
    }

    // An army of the seat in the open, and two units of a race that likes the seat, three fields away.
    private static (ArmyHexSprite Outpost, ArmyHexSprite Talkers) RaiseTalkers(StrategicMap map)
    {
        (ArmyHexSprite outpost, _, MapCoordinate post, _) = Outpost(map);
        for (int race = 0; race < map.Races.Count; race++)
        {
            map.Races.GetRace(race).SetPlayerRelationValue(s_seat, relationValue: 90);
        }

        ArmyHexSprite talkers = new(null) { Holder = map };
        talkers.Army.SetPlayer(PlayerId.Independent);
        for (int i = 0; i < 2; i++)
        {
            Assert.True(talkers.Army.AddUnit(NewUnit(map, player: PlayerId.Independent, isWanted: static unit => unit.GetRace() is not null && unit.MoveTypes.Contains(MoveTypes.Walking)
                && !unit.GetAbilityEnabled(AbilityId.GrassConcealment) && !unit.GetAbilityEnabled(AbilityId.Invisibility))));
        }

        SeatLand land = new(Watch(map));
        MapCoordinate place = land.NeighborsOf(post).SelectMany(land.NeighborsOf).First(field => SeatScout.Distance(field, second: post) == 2 && land.IsFree(field) && talkers.Army.CanPlace(field.X, field.Y, mapLevel: 0)
            && map.MapContainer[0].GetField(field.X, field.Y).TryGetTerrain() == TerrainType.Grass);
        Put(map, sprite: talkers, place: place);
        return (outpost, talkers);
    }

    private static (City City, MapCoordinate Post) TalkingTown(StrategicMap map, ArmyHexSprite outpost, int distance, Predicate<int> isWanted, bool isLarge = false)
    {
        for (int race = 0; race < map.Races.Count; race++)
        {
            map.Races.GetRace(race).SetPlayerRelationValue(s_seat, relationValue: 90);
        }

        foreach (City city in Enumerable.Range(0, count: map.StructureControl.Count).Select(index => map.StructureControl[index]).OfType<City>().Where(static city => city.Player == PlayerId.Independent && !city.IsRazed && city.HexLevel == 0))
        {
            MapCoordinate[] fields = [.. new SeatLand(Watch(map)).NeighborsOf(PlaceOf((Structure)city)).Where(field => map.MapContainer.GetField(field.X, field.Y, field.MapLevel).FindNoneTransparentHexSprite<City>() == city)];
            if (isLarge && fields.Length == 0)
            {
                continue;
            }

            MapField? post = Array.Find(map.MapContainer[0].Fields.ToArray(), field => SeatScout.Distance(field.MapCoordinate, second: PlaceOf((Structure)city)) == distance && (!isLarge || Array.Exists(fields, part => SeatScout.Distance(field.MapCoordinate, second: part) == 1))
                && IsFree(map, field: field, terrain: TerrainType.Grass) && outpost.Army.CanPlace(field.HexX, field.HexY, mapLevel: 0));
            if (post is not null && city.JoinAmount(s_seat) is { } price && isWanted(price))
            {
                return (city, post.MapCoordinate);
            }
        }

        throw new InvalidOperationException("No such town of the map talks.");
    }

    // Plays the talk with a save after each of some counts of frames. Whatever the save interrupts, the seat pays once.
    private static void CheckTalk(MainForm form, Rival rival, string name, string target)
    {
        string start = SaveAs(form, rival: rival, name: "talk.oasg");
        Load(form, save: start);
        string request = rival.WaitForRequest(form);
        string offer = Assert.Single(rival.Status.Offers, handle => handle.StartsWith($"{name}.talk.{target}", comparisonType: StringComparison.Ordinal));
        string line = Assert.Single(rival.Status.View, line => line.StartsWith($"{offer} today", comparisonType: StringComparison.Ordinal));
        int price = int.Parse(System.Text.RegularExpressions.Regex.Match(line, pattern: ", ([0-9]+) gold, ").Groups[1].Value, provider: System.Globalization.CultureInfo.InvariantCulture);
        int gold = form.UI.Engine.StrategicMap.Players[s_seat].Gems;
        List<EventLog> windows = [];
        form.UI.Engine.StrategicMap.ExecutingEventLog += (_, e) => windows.Add(e.Info.Log);
        Press(form, button: ResumeButton);
        rival.Send(form, reply: Reply(request, orders: $$"""{"offer":"{{offer}}"}"""));
        RunUntil(form, () =>
        {
            CloseNotices(form);
            return rival.Status is { Request: { } next } && next != request;
        });
        Assert.DoesNotContain(windows, static log => log is JoinEventLog or CombatEventLog);
        Assert.Equal(gold - price, actual: form.UI.Engine.StrategicMap.Players[s_seat].Gems);
        (int breakCount, string end) = CompareBreaks(form, rival: rival, start: start, orders: $$"""{"offer":"{{offer}}"}""", strideOfFrames: 3);
        Assert.True(breakCount > 3, userMessage: $"{breakCount} breaks");
        Assert.Matches($"{offer} Done Joined: .*\\. Paid {price} gold\\.", ReceiptOf(end, offer: offer));
        Assert.Equal(gold - price, actual: form.UI.Engine.StrategicMap.Players[s_seat].Gems);
    }
}
