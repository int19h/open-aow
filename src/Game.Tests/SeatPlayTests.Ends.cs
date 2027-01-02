using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Seats;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Game.World.Terrain;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>How a goal ends, and that the next view says it.</summary>
public sealed class SeatPlayGoalEndTests(ITestOutputHelper output) : SeatPlayTestBase(output)
{
    private static readonly PlayerId s_seat = PlayerId.Player1;
    private static readonly PlayerId s_enemy = PlayerId.Player10;

    [InstalledCreateFact]
    public Task AGoalAtAWallThatItsUnitsCannotBreachEndsWithTheFirstAssault() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        ArmyHexSprite attackers = new(null) { Holder = map };
        attackers.Army.SetPlayer(s_seat);
        for (int i = 0; i < 3; i++)
        {
            Assert.True(attackers.Army.AddUnit(NewUnit(map, player: s_seat, isWanted: static unit => unit.GetName() == "Orc Swordsman")));
        }

        City city = FaceTown(map, sprite: attackers);
        city.WallType = (int)WallType.Stone;
        ArmyHexSprite guard = new(null) { Holder = map };
        guard.Army.SetPlayer(PlayerId.Independent);
        Assert.True(guard.Army.AddUnit(NewUnit(map, player: PlayerId.Independent, isWanted: static unit => unit.GetName() == "Orc Archer")));
        Put(map, sprite: guard, place: PlaceOf(city));
        string name = new SeatGroup(UnitsOf(attackers.Army)).Name;
        Load(form, save: SaveAs(form, rival: rival, name: "wall.oasg"));
        string request = rival.WaitForRequest(form);
        int battleCount = BattleCount(form);
        string take = rival.Status.Offers.First(handle => handle.StartsWith($"{name}.take.P", comparisonType: StringComparison.Ordinal));
        Press(form, button: ResumeButton);
        rival.Send(form, reply: Reply(request, orders: $$"""{"offer":"{{take}}"},{"offer":"END"}"""));
        request = WaitForNext(form, rival: rival, request: request);

        // The turn stays open once, and the view says which goal it was, why it ended and that it did.
        Assert.Equal((1, battleCount + 1), (form.UI.Engine.StrategicMap.Day, BattleCount(form)));
        string line = Assert.Single(rival.Status.View, static line => line.StartsWith("The goal take P", comparisonType: StringComparison.Ordinal));
        Assert.Contains($" of {name} Orc Swordsman has ended. ", line);
        Assert.EndsWith(" The target is still there.", line);
        Assert.Contains(line, rival.Status.LastOrders[^1].Reason);
        Assert.DoesNotContain($"{name}.stop", collection: rival.Status.Offers);

        // The same goal is refused on this day with the reason, and the turn ends all the same. Nobody attacks again, and
        // no later view tells it.
        rival.Send(form, reply: Reply(request, orders: $$"""{"offer":"{{take}}"},{"offer":"END"}"""));
        request = WaitForNext(form, rival: rival, request: request);
        Assert.Equal([SeatOrderState.Refused, SeatOrderState.Done], rival.States);
        Assert.StartsWith("This goal ended today for these units. ", rival.Status.LastOrders[0].Reason);
        Assert.Contains("The target is still there.", rival.Status.LastOrders[0].Reason);
        Assert.Equal((2, battleCount + 1), (form.UI.Engine.StrategicMap.Day, BattleCount(form)));
        Assert.DoesNotContain(rival.Status.View, static line => line.StartsWith("The goal ", comparisonType: StringComparison.Ordinal));

        // The next day is a new one, and a wall that falls opens the goal on the same day.
        rival.Send(form, reply: Reply(request, orders: $$"""{"offer":"{{take}}"},{"offer":"END"}"""));
        request = WaitForNext(form, rival: rival, request: request);
        Assert.Equal([SeatOrderState.Done, SeatOrderState.Stopped], rival.States);
        map = form.UI.Engine.StrategicMap;
        Assert.Equal((2, battleCount + 2), (map.Day, BattleCount(form)));
        CitiesOf(map).First(static city => city.Player == PlayerId.Independent && city.WallType == (int)WallType.Stone).WallType = (int)WallType.None;
        rival.Send(form, reply: Reply(request, orders: $$"""{"offer":"{{take}}"}"""));
        _ = WaitForNext(form, rival: rival, request: request);
        Assert.Equal([SeatOrderState.Done], rival.States);
    });

    [InstalledCreateFact]
    public Task AProgramThatNeverEndsADayGetsNoMoreViewsOfIt() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        string explore = rival.Status.Offers.First(static handle => handle.EndsWith(".explore", comparisonType: StringComparison.Ordinal));
        Press(form, button: ResumeButton);
        int viewCount = 0;
        for (; rival.Status.Day == 1 && viewCount < 2 * SeatPlay.LongestDay; viewCount++)
        {
            rival.Send(form, reply: Reply(request, orders: $$"""{"offer":"{{explore}}"}"""));
            request = WaitForNext(form, rival: rival, request: request);
        }

        Assert.Equal((SeatPlay.LongestDay, 2), (viewCount, form.UI.Engine.StrategicMap.Day));
        SeatJournalEntry.Replied reply = form.SeatWatch!.Play!.Journal.OfType<SeatJournalEntry.Replied>().Last();
        Assert.Equal((true, "The seat had 33 views on this day. The game ends its turn."), (reply.IsDefault, reply.Why));

        // A recorded run never asks for that decision, and it is no missing one.
        RecordedSeatExchange record = new(form.SeatWatch.Play.Journal);
        foreach (SeatJournalEntry.Requested asked in form.SeatWatch.Play.Journal.OfType<SeatJournalEntry.Requested>().Take(SeatPlay.LongestDay))
        {
            record.Publish(new SeatStatus { State = "", Text = "", Seat = 1, Day = 1, Request = asked.Request });
        }

        Assert.Null(record.FindUnasked(0, endDay: null));
    });

    [InstalledCreateFact]
    public Task AGoalEndsWhenWaitingDoesNotHelpAndAfterThreeDaysWithTheSameStop() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        City city = FaceTown(map);
        GiveSite(map, site: city, player: s_enemy);
        map.Players.SetDiplomaticRelation(s_seat, otherPlayer: s_enemy, relation: DiplomaticRelation.War);
        SeatScout scout = Watch(map);
        SeatJourney journey = Take(scout, city: city);

        // The seat makes peace with the owner, and the units do not go on.
        map.Players.SetDiplomaticRelation(s_seat, otherPlayer: s_enemy, relation: DiplomaticRelation.Peace);
        Assert.Equal((SeatOrderState.Stopped, $"The goal take {journey.Target.Name} of {journey.Group.Name} {journey.Group.Units[0].Name} has ended. A treaty protects the target."), Next(scout));
        Assert.Empty(scout.Journeys);

        // The same goal is refused for these units and for some of them, until the day or the reason is over.
        SeatUnit[] units = [.. journey.Group.Units];
        Assert.Equal(("This goal ended today for these units. A treaty protects the target. Give them another order, or leave them where they are.", false), Ask(scout, target: journey.Target, units: units));
        Assert.Equal(Ask(scout, target: journey.Target, units: units), actual: Ask(new SeatScout(map, seat: s_seat, previous: JsonSerializer.Deserialize<SeatSightings>(JsonSerializer.Serialize(scout.Sightings))), target: journey.Target, units: units[..1]));
        map.Day = 2;
        Assert.Equal((null, true), Ask(scout, target: journey.Target, units: units));
        map.Day = 1;
        map.Players.SetDiplomaticRelation(s_seat, otherPlayer: s_enemy, relation: DiplomaticRelation.War);
        Assert.Equal((null, true), Ask(scout, target: journey.Target, units: units));

        // No way leads over land that nobody of the seat knows.
        map.Players.SetDiplomaticRelation(s_seat, otherPlayer: s_enemy, relation: DiplomaticRelation.War);
        scout = Watch(map);
        SeatLand land = new(scout);
        MapCoordinate unknown = map.MapContainer[0].Fields.ToArray().Select(static field => field.MapCoordinate).First(field => !scout.GroundAt(field).IsKnown && land.NeighborsOf(field).All(neighbor => !scout.GroundAt(neighbor).IsKnown));
        journey = Take(scout, city: city);
        scout.Keep(journey with { Target = new SeatTarget("a field", Place: unknown) });
        Assert.Equal((SeatOrderState.Stopped, $"The goal take a field of {journey.Group.Name} {journey.Group.Units[0].Name} has ended. {SeatText.NoKnownWay}"), Next(scout));
        Assert.Contains(SeatText.NoKnownWay, Ask(scout, target: new SeatTarget("a field", Place: unknown), units: units).Refusal);
        Assert.Equal((null, true), Ask(scout, target: journey.Target, units: units));

        // Something on the way is worth a wait. The same thing on three days in a row is not.
        SeatStop blocked = new(SeatStopKind.WayBlocked, Text: SeatText.WayIsBlocked), news = new(SeatStopKind.EnemyNear, Text: "E1 came near, at 1,1.");
        foreach ((int[] days, SeatStop stop, bool isOver) in new[] { ([1, 2], blocked, false), ([1, 2, 3], blocked, true), ([1, 2, 4, 5], blocked, false), ([1, 1, 1], blocked, false), (new[] { 1, 2, 3, 4 }, news, false) })
        {
            scout = Watch(map);
            _ = Take(scout, city: city);
            foreach (int day in days)
            {
                map.Day = day;
                SeatGoals.Stop(scout, journey: SeatGoals.Renew(Assert.Single(scout.Journeys)), stop: stop);
            }

            Assert.Equal(isOver, actual: scout.Journeys.Count == 0);
            Assert.Equal(isOver ? ["Something holds the way. That is so on 3 days in a row."] : [], scout.EndedGoals.Select(static goal => goal.Reason));
        }

        map.Day = 1;

        static (string? Refusal, bool HoldsTurn) Ask(SeatScout scout, SeatTarget target, SeatUnit[] units)
            => new SeatGoalOffer("take", subject: "", goal: SeatGoalKind.Take, target: target, unitCount: 9, units: units) is var offer ? (offer.Refusal(scout, units: units), offer.HoldsTurn(scout, units: units)) : default;

        static SeatJourney Take(SeatScout scout, City city)
        {
            SeatSite site = scout.FindSite(PlaceOf(city))!;
            SeatUnit[] units = UnitsOf(scout.Player.Armies[0]);
            SeatTarget target = new(SeatView.Line($"P{site.Number} {site.Name}"), Place: site.Place, Site: site.Number, IsOwnerKnown: true, Owner: site.Owner);
            Assert.Equal(SeatOrderState.Done, new SeatGoalOffer("take", subject: "", goal: SeatGoalKind.Take, target: target, unitCount: 9, units: units).Start(scout, units: units).State);
            return Assert.Single(scout.Journeys);
        }

        static (SeatOrderState State, string? Reason) Next(SeatScout scout) => new SeatTurnEnd(scout, isResumed: false).Next() is var progress ? (progress.State, progress.Reason) : default;
    });

    [InstalledCreateFact]
    public Task TheNextViewNamesEachGoalThatEnded() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Army army = map.Players[s_seat].Armies[0];
        SeatUnit[] units = UnitsOf(army);
        string name = $"{new SeatGroup(units).Name} {units[0].Name}";
        SeatScout scout = Explore(Watch(map), units: units);

        // Less than half of the group leaves the goal alone. Most of it ends the goal.
        scout.TakeUnits([units[4]]);
        Assert.Empty(scout.EndedGoals);
        scout.TakeUnits(units[1..4]);
        string lost = $"The goal explore of {name} has ended. Another order took its units.";
        Assert.Contains(lost, collection: Facts(scout));

        // The line stays until the seat answered a view that has it, also after a load.
        scout = new SeatScout(map, seat: s_seat, previous: JsonSerializer.Deserialize<SeatSightings>(JsonSerializer.Serialize(scout.Sightings)));
        Assert.Contains(lost, collection: Facts(scout));
        SeatNews news = SeatView.Read(scout, play: 1, decision: 1).News;
        _ = Explore(scout, units: units);
        Assert.Equal(SeatOrderState.Done, new SeatHaltOffer("stop", subject: "", target: "", travelers: units).Start(scout, units: []).State);
        scout.MarkTold(news);
        string[] facts = Facts(scout);
        Assert.DoesNotContain(lost, collection: facts);
        Assert.Contains($"The goal explore of {name} has ended. You ended it.", collection: facts);

        // The last unit of a group falls.
        ArmyHexSprite scouts = Raise(map, player: s_seat, isConcealed: false);
        Put(map, sprite: scouts, place: new SeatLand(scout).NeighborsOf(army.Location).First(field => SeatUnits.FindArmy(map, location: field) is null && scouts.Army.CanPlace(field.X, field.Y, mapLevel: 0)));
        SeatUnit[] fallen = UnitsOf(scouts.Army);
        scout = Explore(Watch(map), units: fallen);
        map.SynchronizeBegin();
        scouts.Army.Units[0].Killed();
        map.SynchronizeEnd();
        Assert.Contains($"The goal explore of {new SeatGroup(fallen).Name} {fallen[0].Name} has ended. No unit of the group is left.", collection: Facts(scout));
        Assert.Empty(scout.Journeys);

        static SeatScout Explore(SeatScout scout, SeatUnit[] units)
        {
            _ = new SeatGoalOffer("explore", subject: "", goal: SeatGoalKind.Explore, target: new SeatTarget("the unknown land", Place: default), unitCount: 0, units: units).Start(scout, units: units);
            return scout;
        }
    });

    [InstalledCreateFact]
    public Task ASecondSpellInOneReplyIsRefused() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        string[] studies = [.. rival.Status.Offers.Where(static offer => offer.StartsWith("R.", comparisonType: StringComparison.Ordinal)).Take(2)];
        Press(form, button: ResumeButton);
        rival.Send(form, reply: Reply(request, orders: $$"""{"offer":"{{studies[0]}}"},{"offer":"{{studies[1]}}"}"""));
        _ = WaitForNext(form, rival: rival, request: request);
        Assert.Equal([SeatOrderState.Done, SeatOrderState.Refused], rival.States);
        Assert.Matches("^You already learn .*, and one spell runs at a time\\.$", rival.Status.LastOrders[1].Reason);
        Assert.Equal(studies[0], actual: $"R.{form.UI.Engine.StrategicMap.Players[s_seat].MagicControl.ResearchSpellId?.Value}");
    });

    private static int BattleCount(MainForm form) => new SeatScout(form.UI.Engine.StrategicMap, seat: s_seat).Battles().Count();

    private static string WaitForNext(MainForm form, Rival rival, string request)
    {
        RunUntilQuiet(form, () =>
        {
            CloseNotices(form);
            return rival.Status.Request is { } next && next != request;
        });
        return rival.Status.Request!;
    }
}

/// <summary>The length of a view has a limit, and nothing that the seat has to know falls out of it.</summary>
public sealed class SeatPlayLongViewTests(ITestOutputHelper output) : SeatPlayTestBase(output)
{
    private const int ArmyCount = 60, TownCount = 40, PlaceCount = 200, BagCount = 20;
    private static readonly PlayerId s_seat = PlayerId.Player1;

    [InstalledCreateFact]
    public Task ALargeStateFitsIntoTheLimitAndKeepsWhatMatters() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Player seat = map.Players[s_seat];
        foreach (City city in CitiesOf(map).Where(static city => city.Player != s_seat).Take(TownCount - CitiesOf(map).Count(static city => city.Player == s_seat)).ToArray())
        {
            foreach (MapCoordinate field in new SeatLand(Watch(map)).NeighborsOf(PlaceOf(city)).Append(PlaceOf(city)))
            {
                if (SeatUnits.FindArmy(map, location: field) is { } guard && guard.Army.Player != s_seat)
                {
                    guard.Owner = null;
                }
            }

            GiveSite(map, site: city, player: s_seat);
        }

        MapCoordinate[] fields = [.. map.MapContainer[0].Fields.ToArray().Where(static field => field.HexX % 3 == 0 && field.HexY % 3 == 0).Where(field => IsFree(map, field: field, terrain: TerrainType.Grass)).Select(static field => field.MapCoordinate)];
        for (int i = 0; seat.Armies.Count < ArmyCount; i++)
        {
            ArmyHexSprite sprite = Raise(map, player: s_seat, isConcealed: false);
            Assert.True(sprite.Army.AddUnit(NewUnit(map, player: s_seat, isConcealed: false)));
            if (sprite.Army.CanPlace(fields[i].X, fields[i].Y, mapLevel: 0))
            {
                Put(map, sprite: sprite, place: fields[i]);
            }
            else
            {
                sprite.Army.SetPlayer(PlayerId.Independent);
            }
        }

        // The record of a long game: places all over the map and items beside them.
        SeatSightings known = Watch(map).Sightings;
        MapCoordinate[] free = [.. map.MapContainer[0].Fields.ToArray().Where(static field => field.HexX % 2 == 1).Where(field => IsFree(map, field: field, terrain: TerrainType.Grass) && map.FoggedForPlayer(field.HexX, field.HexY, mapLevel: 0, player: s_seat)).Select(static field => field.MapCoordinate)];
        SeatSite[] places = [.. Enumerable.Range(0, count: PlaceCount).Select(index => new SeatSite { Number = known.NextSiteNumber + index, Kind = SeatSiteKind.Holding, Name = "Old Mine", Place = free[index * (free.Length / PlaceCount)], Fields = [free[index * (free.Length / PlaceCount)]], SeenDay = 1, Owner = 0, IsGuarded = true })];
        SeatBag[] bags = [.. Enumerable.Range(1, count: BagCount).Select(index => new SeatBag(known.NextBagNumber + index, Place: free[index], SeenDay: 1, IsSeen: false, Items: null))];
        known = known with { Sites = [.. known.Sites, .. places], NextSiteNumber = known.NextSiteNumber + PlaceCount, Bags = bags, NextBagNumber = known.NextBagNumber + BagCount + 1 };
        Assert.Equal((ArmyCount, TownCount), (seat.Armies.Count, CitiesOf(map).Count(static city => city.Player == s_seat)));

        // The seat met every other player and they met each other, so each one has a line with its offers.
        Player[] others = [.. Enumerable.Range(1, count: map.Players.Count - 1).Select(index => map.Players[index]).Where(static player => player.Status == PlayerStatus.Playing)];
        foreach (Player first in others)
        {
            foreach (Player second in others.Where(second => second != first))
            {
                first.PlayerSeen(second.PlayerIndex);
                map.Players.SetDiplomaticRelation(first.PlayerIndex, otherPlayer: second.PlayerIndex, relation: DiplomaticRelation.War);
            }
        }

        // Every army waits for an order. Then most of them have a goal.
        foreach (int goalCount in new[] { 0, 45 })
        {
            SeatScout scout = new(map, seat: s_seat, previous: known);
            scout.Observe();
            SeatGroup[] groups = [.. seat.Armies.Select(SeatGroup.Of)];
            foreach (SeatGroup group in groups.TakeLast(goalCount))
            {
                _ = new SeatGoalOffer("explore", subject: "", goal: SeatGoalKind.Explore, target: new SeatTarget("the unknown land", Place: default), unitCount: 0, units: group.Units).Start(scout, units: group.Units);
            }

            SeatView view = SeatView.Read(scout, play: 1, decision: 1);
            int size = SeatView.CountTokens(view.Lines);
            Console.WriteLine($"SIZE goals {goalCount}: {size} tokens, {view.Lines.Count} lines");
            foreach (string line in view.Lines)
            {
                Console.WriteLine($"{ViewMarker}{goalCount} {line}");
            }

            Assert.InRange(size, low: SeatView.LongestView / 2, high: SeatView.LongestView);
            string text = string.Join('\n', values: view.Lines);
            Assert.All(others.Where(player => player != seat), player => Assert.Contains(SeatView.Line($"L{player.PlayerIndex!.Value.Index}.peace"), text));
            foreach (SeatGroup group in groups.SkipLast(goalCount))
            {
                _ = Assert.Single(view.Lines, line => line.StartsWith($"{group.Name} ", comparisonType: StringComparison.Ordinal) && line.Contains(" HP ", comparisonType: StringComparison.Ordinal));
                Assert.Contains(view.Offers, offer => offer.Handle.StartsWith($"{group.Name}.", comparisonType: StringComparison.Ordinal));
            }

            foreach (SeatGroup group in groups.TakeLast(goalCount))
            {
                Assert.Contains($"{group.Name}.stop ", text);
                Assert.Contains(view.Offers, offer => offer.Handle == $"{group.Name}.stop");
            }

            Assert.Equal(TownCount, actual: view.Lines.Count(static line => line.StartsWith('S') && line.Contains(" City ", comparisonType: StringComparison.Ordinal)));

            // Each offer stands in the text, and each word that reads as an order is one.
            Assert.All(view.Offers, offer => Assert.Contains(offer.Handle, text));
            CheckHandles(view);

            // A town with the units of an earlier town names that town in the place of its list.
            Assert.Contains(" are the units of S", text);

            // What falls out first is gone before the lists that matter more.
            Assert.DoesNotContain(" pay nothing: ", text);
            Assert.Contains(view.Lines, static line => line.StartsWith('P') && line.Contains(".take.P", comparisonType: StringComparison.Ordinal));
            Assert.Contains(view.Lines, static line => line.StartsWith("And ", comparisonType: StringComparison.Ordinal) && line.Contains(" more places ", comparisonType: StringComparison.Ordinal));
            Assert.Contains(view.Lines, static line => line.StartsWith("And ", comparisonType: StringComparison.Ordinal) && line.EndsWith(" more places with items further away.", comparisonType: StringComparison.Ordinal));

            // Each place that the text names for an order has its line.
            Assert.All(view.Offers.OfType<SeatGoOffer>().Where(static offer => offer.Target.Site is not null), offer
                => Assert.Contains(view.Lines, line => line.StartsWith(SeatView.Line($"P{offer.Target.Site} "), comparisonType: StringComparison.Ordinal) || line.StartsWith(SeatView.Line($"S{offer.Target.Site} "), comparisonType: StringComparison.Ordinal)));
            Assert.Equal(view.Id, actual: SeatView.Read(scout, play: 1, decision: 1).Id);
            if (goalCount != 0)
            {
                ShowHurtArmies(scout, view: view, quiet: groups[^1], wounded: groups[^2], smaller: groups[^3], burning: groups[^4]);
            }
        }

        // An army that works without news keeps its line when the seat does not know yet how it is.
        void ShowHurtArmies(SeatScout scout, SeatView view, SeatGroup quiet, SeatGroup wounded, SeatGroup smaller, SeatGroup burning)
        {
            scout.MarkTold(view.News);
            map.SynchronizeBegin();
            TroopOf(wounded, index: 0).SetHitPoints(checked((sbyte)(TroopOf(wounded, index: 0).GetHitPoints() - 1)));

            // The oldest unit gives the group its name.
            TroopOf(smaller, index: smaller.Units[0].Id == smaller.Number ? 1 : 0).Killed();
            map.SynchronizeEnd();
            MapCoordinate fire = scout.FindUnits(burning.Units)!.Value;
            Assert.NotNull(map.Engine.GamePack.FireControl.PlaceFire(fire.X, fire.Y, mapLevel: 0, fireType: FireType.Large));
            scout.Observe();
            view = SeatView.Read(scout, play: 1, decision: 2);
            Assert.Equal([0, 1, 1, 1], new[] { quiet, wounded, smaller, burning }.Select(group => view.Lines.Count(line => line.StartsWith($"{group.Name} ", comparisonType: StringComparison.Ordinal) && line.Contains(" HP ", comparisonType: StringComparison.Ordinal))));
            Assert.InRange(SeatView.CountTokens(view.Lines), low: 1, high: SeatView.LongestView);

            // The seat answered a view with it, so it is no news anymore. The fire still burns.
            scout.MarkTold(view.News);
            view = SeatView.Read(scout, play: 1, decision: 3);
            Assert.Equal([0, 0, 1], new[] { wounded, smaller, burning }.Select(group => view.Lines.Count(line => line.StartsWith($"{group.Name} ", comparisonType: StringComparison.Ordinal) && line.Contains(" HP ", comparisonType: StringComparison.Ordinal))));
        }

        Troop TroopOf(SeatGroup group, int index) => seat.Armies.SelectMany(static army => army.Units).First(troop => troop.UnitId == group.Units[index].Id);
    });

    [Fact]
    public void NoFixedTextHoldsAWordThatReadsAsAnOrder()
    {
        string[] texts = [.. typeof(SeatText).GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Where(static field => field.IsLiteral && field.FieldType == typeof(string)).Select(static field => (string)field.GetRawConstantValue()!)];
        Assert.True(texts.Length > 100);
        Assert.Empty(texts.SelectMany(WordsLikeHandles));
    }

    [Fact]
    public void AListSaysHowManyLinesItLeavesOut()
    {
        // What something names stays wherever it stands, and a line can hold several entries.
        SeatTailList list = new([new SeatListLine("a", isNeeded: false, use: SeatUse.OpenTown, offers: []), new SeatListLine("b", isNeeded: true, use: SeatUse.Items, offers: []), new SeatListLine("c", isNeeded: false, use: SeatUse.FarTown, offers: [], count: 2), new SeatListLine("d", isNeeded: false, use: SeatUse.OpenTown, offers: [])], totalCount: 7, rest: "more letters");
        Assert.Equal(["a", "b", "c", "d", "And 2 more letters."], list.Lines);

        // The least use goes out first, and of the same use the last line.
        foreach ((SeatUse use, string[] lines) in new (SeatUse, string[])[] { (SeatUse.FarTown, ["a", "b", "d", "And 4 more letters."]), (SeatUse.OpenTown, ["a", "b", "And 5 more letters."]), (SeatUse.OpenTown, ["b", "And 6 more letters."]) })
        {
            Assert.Equal(use, actual: list.LeastUse);
            list.Shorten();
            Assert.Equal(lines, actual: list.Lines);
        }

        Assert.Null(list.LeastUse);
        Assert.Equal(["a"], new SeatTailList([new SeatListLine("a", isNeeded: false, use: SeatUse.Items, offers: [])], totalCount: 1, rest: "more letters").Lines);
    }
}

/// <summary>The files of a match: its result and the companion of a save.</summary>
public sealed class SeatPlayFileTests(ITestOutputHelper output) : SeatPlayTestBase(output)
{
    private static readonly PlayerId s_seat = PlayerId.Player1;
    private static readonly PlayerId s_enemy = PlayerId.Player10;

    [InstalledCreateFact]
    public Task AWindowThatClosesAfterTheLastTurnWritesTheResult() => RunAlone(isSmallMap: true, lastDay: 1, play: static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Press(form, button: ResumeButton);
        rival.Send(form, reply: Reply(request, orders: EndReply));
        RunUntilQuiet(form, () => map.Day == 2);
        Assert.NotEqual("over", rival.Status.State);
        Assert.Empty(Results(rival));

        // Another program reads the file of an older match of the same name for a moment.
        string result = Path.Combine(rival.Folder, "result-1.json");
        File.WriteAllText(result, contents: "old");
        using (FileStream reader = new(result, mode: FileMode.Open, access: FileAccess.Read, share: FileShare.Read))
        {
            _ = Task.Delay(200).ContinueWith(_ => reader.Dispose(), scheduler: TaskScheduler.Default);
            form.SeatWatch!.Dispose();
        }

        SeatResult written = JsonSerializer.Deserialize<SeatResult>(File.ReadAllText(Assert.Single(Results(rival))), options: SeatJson.Options)!;
        Assert.Equal((SeatOutcome.Limit, 2), (written.Outcome, written.Day));
        Assert.Equal("over", rival.Status.State);
        Assert.Empty(Directory.GetFiles(rival.Folder, searchPattern: "*.tmp"));
    });

    [InstalledCreateFact]
    public Task AWindowThatClosesBeforeTheEndWritesNoResult() => RunAlone(isSmallMap: true, lastDay: 1, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        form.SeatWatch!.Dispose();
        Assert.Empty(Results(rival));
        Assert.Equal("closed", rival.Status.State);
    });

    [InstalledCreateFact]
    public Task APlayerWhoIsOutDoesNotCountForTheScore() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        map.SynchronizeBegin();
        map.Players[s_enemy].SetGameOverStatus(GameOverStatus.Lost);
        map.SynchronizeEnd();
        ArmyHexSprite rest = Raise(map, player: s_enemy, isConcealed: false);
        Put(map, sprite: rest, place: FoggedField(map));
        SeatResult result = SeatResult.Of(map, seat: s_seat, outcome: SeatOutcome.Limit, lastDay: 1, journal: []);
        SeatStanding loser = Assert.Single(result.Players, static player => player.Player == s_enemy.Index);
        Assert.Equal(GameOverStatus.Lost, actual: loser.State);
        Assert.NotEqual(0, actual: loser.UnitValue);
        SeatStanding[] others = [.. result.Players.Where(static player => player.State == GameOverStatus.None)];
        Assert.Equal((((double)result.Players[0].Towns / others.Sum(static player => player.Towns)) + ((double)result.Players[0].UnitValue / others.Sum(static player => player.UnitValue))) / 2, actual: result.Score, precision: 3);
        Assert.Contains("the players who are still in the game", SeatText.MatchEnds);
    });

    [InstalledCreateFact]
    public Task ACompanionOfAnotherVersionSaysWhyItDoesNotCount() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        string save = SaveAs(form, rival: rival, name: "version.oasg"), companion = FileSeatStore.CompanionOf(save);
        FileSeatStore store = new(static () => throw new InvalidOperationException());
        Assert.Equal((true, null), (store.Load(save).Play is not null, store.Load(save).Problem));

        // The older version has other members, and the name of the format is what counts.
        File.WriteAllText(companion, contents: """{"format":"openaow-seat-save-1","old":[1]}""");
        (SeatCheckpoint? play, string? problem) = store.Load(save);
        Assert.Null(play);
        Assert.EndsWith(" has the format openaow-seat-save-1, and this version reads openaow-seat-save-2", problem);
        File.WriteAllText(companion, contents: "[]");
        Assert.Contains(" has the format without a name, ", store.Load(save).Problem);
        File.Delete(companion);
        Assert.EndsWith(" has no record of a seat", store.Load(save).Problem);
        Load(form, save: save);
        Assert.Empty(rival.States);
    });

    /// <summary>
    /// The save of day 5 and its companion come from the build of 2ba76ffa1, whose record had no notes and no cast. A new
    /// member of the record leaves such a companion as it is.
    /// </summary>
    [InstalledCreateFact]
    public Task ACompanionOfAnOlderBuildGoesOn() => RunAlone(isSmallMap: true, play: static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        string save = SaveAs(form, rival: rival, name: "older.oasg"), old = Path.Combine(TestData.Directory!, "seats", "three-banks-day-5.oasg");
        File.Copy(old, destFileName: save, overwrite: true);
        File.Copy(FileSeatStore.CompanionOf(old), destFileName: FileSeatStore.CompanionOf(save), overwrite: true);
        Load(form, save: save);
        SeatSightings record = form.SeatWatch!.Play!.Sightings;
        Assert.Equal((5, null, null), (record.Day, record.Notes, record.Cast));
        Assert.Equal(3, actual: record.Sites.Count(static site => site.SeenDay is not null));
        _ = Assert.Single(record.Journeys);
        Assert.Contains(form.SeatWatch.Play.Journal, static entry => entry is SeatJournalEntry.Replied);
    });

    private static string[] Results(Rival rival) => Directory.GetFiles(rival.Folder, searchPattern: "result-*.json");
}

public abstract partial class SeatPlayTestBase
{
    // The army of the seat stands two fields from the middle of a town without guards and sees it.
    private protected static void CheckHandles(SeatView view)
        => Assert.All(view.Lines.SelectMany(static line => WordsLikeHandles(line).Select(word => (Line: line, Handle: word))),
            word => Assert.True(view.FindOffer(word.Handle) is not null, userMessage: $"{word.Handle} in {word.Line}"));

    // A letter, perhaps a number, and a point before the next word, as each order has it.
    private protected static IEnumerable<string> WordsLikeHandles(string text) => Regex.Matches(text, pattern: @"\b[A-Z]+[0-9]*(\.[A-Za-z0-9]+)+\b").Select(static match => match.Value);

    private protected static City FaceTown(StrategicMap map, ArmyHexSprite? sprite = null)
    {
        Army army = sprite?.Army ?? map.Players[s_seat].Armies[0];
        City city = CitiesOf(map).First(static city => city.Player == PlayerId.Independent);
        foreach (Army guard in map.Players[PlayerId.Independent].Armies.Where(guard => SeatScout.Distance(guard.Location, second: PlaceOf(city)) < 8).ToArray())
        {
            guard.FindArmyHexSprite()!.Owner = null;
        }

        Put(map, sprite: sprite ?? army.FindArmyHexSprite()!, place: map.MapContainer[0].Fields.ToArray().First(field => SeatScout.Distance(field.MapCoordinate, second: PlaceOf(city)) == 2
            && IsFree(map, field: field, terrain: TerrainType.Grass) && army.CanPlace(field.HexX, field.HexY, mapLevel: 0)).MapCoordinate);
        return city;
    }

    private protected static IEnumerable<City> CitiesOf(StrategicMap map) => Enumerable.Range(0, count: map.StructureControl.Count).Select(index => map.StructureControl[index]).OfType<City>();
}
