using System.Text.Json;
using Aow.Game.Draw;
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

/// <summary>What the seat remembers, where its groups can go, and what stops them.</summary>
public sealed class SeatPlaySightingTests(ITestOutputHelper output) : SeatPlayTestBase(output)
{
    private static readonly PlayerId s_seat = PlayerId.Player1;
    private static readonly PlayerId s_enemy = PlayerId.Player2;

    [InstalledCreateFact]
    public Task ARouteOverAKnownMapIsTheWayOfTheGame() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        typeof(GameMap).GetProperty(nameof(GameMap.FogEnabled))!.SetValue(map, value: false);
        map.ExplorationEnabled = false;
        Press(form, button: "Seat10Btn");
        int undergroundCount = 0;
        Compare("walking", terrain: TerrainType.Grass, units: [Unit(static unit => unit.MoveTypes == MoveTypes.Walking)]);
        Compare("flying", terrain: TerrainType.Grass, units: [Unit(static unit => unit.MoveTypes.Contains(MoveTypes.Flying))]);
        Compare("mixed", terrain: TerrainType.Grass, units: [Unit(static unit => unit.MoveTypes == MoveTypes.Walking), Unit(static unit => unit.MoveTypes.Contains(MoveTypes.Flying)), Unit(static unit => unit.MoveTypes.Contains(MoveTypes.Forestry))]);
        Compare("ship", terrain: TerrainType.Water, units: [Unit(static unit => unit.IsTransporter() && unit.MoveTypes.Contains(MoveTypes.Swimming) && !unit.MoveTypes.Contains(MoveTypes.Flying))]);
        Assert.NotEqual(0, undergroundCount);
        GoThroughACave();

        // A group beside a cave walks to a field beside the exit on the other level.
        void GoThroughACave()
        {
            ArmyHexSprite sprite = new(null) { Holder = map };
            sprite.Army.SetPlayer(s_seat);
            Assert.True(sprite.Army.AddUnit(Unit(static unit => unit.MoveTypes == MoveTypes.Walking)));
            SeatScout scout = Watch(map);
            SeatLand land = new(scout);
            SeatWalker walker = SeatWalker.Of(sprite.Army, units: TroopSelection.All(sprite.Army));
            (MapCoordinate source, MapCoordinate goal) = scout.Links.Where(static link => link.Source.MapLevel != link.Target.MapLevel)
                .SelectMany(link => from source in land.NeighborsOf(link.Source) from goal in land.NeighborsOf(link.Target) select (source, goal))
                .First(way => IsOpen(way.source) && IsOpen(way.goal));
            Put(map, sprite: sprite, place: source);
            SeatRoute route = new SeatLand(scout).FindWay(source, walker: walker, end: new SeatWayEnd(field => field == goal, entries: []))!.Route;
            Assert.InRange(route.Cost, low: 3, high: walker.PointsToday);
            int expectedPoints = sprite.Army.MovePoints(TroopSelection.All(sprite.Army)) - route.Cost;
            SeatProgress progress = Walk(form, scout: scout, errand: new SeatTravel(scout, journey: new SeatJourney { Group = new SeatGroup(UnitsOf(sprite.Army)), Target = new SeatTarget("a field", Place: goal), Place = source, KnownArmies = scout.KnownArmies() }));
            Assert.Equal(SeatOrderState.Done, progress.State);
            Army arrived = SeatUnits.FindArmy(map, location: goal)!.Army;
            Assert.Equal(expectedPoints, actual: arrived.MovePoints(TroopSelection.All(arrived)));

            bool IsOpen(MapCoordinate field) => land.IsFree(field) && land.EntryCost(walker, field: field) != MovePoints.Impassable
                && !scout.Sites.Any(site => site.Fields.Contains(field));
        }

        Unit Unit(Predicate<Unit> isWanted) => NewUnit(map, player: s_seat, isWanted: isWanted);

        void Compare(string name, TerrainType terrain, Unit[] units)
        {
            ArmyHexSprite sprite = new(null) { Holder = map };
            sprite.Army.SetPlayer(s_seat);
            Assert.All(units, unit => Assert.True(sprite.Army.AddUnit(unit)));
            MapField start = map.MapContainer[0].Fields.ToArray().First(field => field.HexX is > 20 and < 100 && field.HexY is > 60 and < 110 && IsFree(map, field: field, terrain: terrain)
                && Enumerable.Range(1, count: HexGeometry.NeighborCount).All(number => HexGeometry.CenterHexNumberToHex(field.HexX, field.HexY, hexNumber: number) is var (x, y) && map.MapContainer[0].GetField(x, y).TryGetTerrain() == terrain));
            Assert.True(map.PlaceHex(sprite, start.HexX, start.HexY, mapLevel: 0));
            SeatScout scout = Watch(map);
            SeatLand land = new(scout);
            TroopSelection all = TroopSelection.All(sprite.Army);
            SeatWalker walker = SeatWalker.Of(sprite.Army, units: all);
            List<string> differences = [];
            int reachedCount = 0;
            for (int i = 0; i < map.MapContainer.Width * map.MapContainer.Height * map.MapContainer.LevelCount; i += 113)
            {
                int rest = i % (map.MapContainer.Width * map.MapContainer.Height);
                MapCoordinate target = new(rest % map.MapContainer.Width, Y: rest / map.MapContainer.Width, MapLevel: i / (map.MapContainer.Width * map.MapContainer.Height));
                if (!land.IsFree(target) || target == sprite.Army.Location)
                {
                    continue;
                }

                SeatRoute? route = land.FindWay(sprite.Army.Location, walker: walker, end: new SeatWayEnd(field => field == target, entries: []))?.Route;
                using MoveControlSettings way = ArmyHexSprite.FindPath(sprite, units: all, target.X, target.Y, mapLevel: target.MapLevel);
                int? cost = way.Path.Count == 0 ? null : way.Path.GetMovePoints();
                if (route?.Cost != cost)
                {
                    differences.Add($"{target}: seat {route?.Cost}, game {cost}");
                }

                reachedCount += route is null ? 0 : 1;
                undergroundCount += route is not null && target.MapLevel != 0 ? 1 : 0;
            }

            Assert.True(differences.Count == 0, userMessage: $"{name}: {differences.Count} of {reachedCount}: {string.Join("; ", values: differences.Take(12))}");
            Assert.InRange(reachedCount, low: 12, high: int.MaxValue);

            // The group walks as far as it can today and pays what the route said.
            MapCoordinate goal = sprite.Army.Location;
            int goalCost = 0;
            land.Search(sprite.Army.Location, walker: walker, maximumCost: walker.PointsToday, ignoresArmies: false, visit: (field, cost) =>
            {
                (goal, goalCost) = land.IsFree(field) ? (field, cost) : (goal, goalCost);
                return true;
            });
            Assert.NotEqual(0, goalCost);
            int expectedPoints = sprite.Army.MovePoints(all) - goalCost;
            SeatUnit[] travelers = UnitsOf(sprite.Army);
            SeatProgress progress = Walk(form, scout: scout, errand: new SeatTravel(scout, journey: new SeatJourney { Group = new SeatGroup(travelers), Target = new SeatTarget("a field", Place: goal), Place = sprite.Army.Location, KnownArmies = scout.KnownArmies() }));
            Assert.Equal(SeatOrderState.Done, progress.State);
            Army arrived = SeatUnits.FindArmy(map, location: goal)!.Army;
            Assert.Equal(expectedPoints, actual: arrived.MovePoints(TroopSelection.All(arrived)));
        }
    });

    [InstalledCreateFact]
    public Task WhatHappensUnderTheFogChangesNoWordAndNoOffer() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        map.Players.SetDiplomaticRelation(s_seat, otherPlayer: s_enemy, relation: DiplomaticRelation.War);
        (ArmyHexSprite outpost, PlayerStructure site, MapCoordinate post, MapCoordinate away) = Outpost(map);

        // The outpost looks at a site and goes away. The site and its guards stay in the memory.
        ArmyHexSprite guard = Raise(map, player: s_enemy, isConcealed: false);
        GiveSite(map, site: site, player: s_enemy);
        Put(map, sprite: guard, place: PlaceOf(site));
        SeatScout scout = Watch(map);
        string name = $"P{scout.FindSite(PlaceOf(site))!.Number}";
        string enemy = map.Players[s_enemy].GetName();
        Assert.Contains(Facts(scout), line => line.StartsWith($"{name} ", comparisonType: StringComparison.Ordinal) && line.Contains($"{enemy} (war), seen now, E", comparisonType: StringComparison.Ordinal));
        map.Day = 2;
        Put(map, sprite: outpost, place: away);
        string[] before = Facts(scout);
        Assert.True(map.FoggedForPlayer(site.HexX, site.HexY, mapLevel: site.HexLevel, player: s_seat));
        string remembered = Assert.Single(before, line => line.StartsWith($"{name} ", comparisonType: StringComparison.Ordinal));
        Assert.Contains("last seen day 1", remembered);
        Assert.Contains("inside on day 1", remembered);

        // Nobody tells the seat about a stronger guard, guards that leave, a new owner, or another army on the way.
        Assert.True(guard.Army.AddUnit(NewUnit(map, player: s_enemy, isConcealed: false)));
        Assert.Equal(before, actual: Facts(scout));
        Put(map, sprite: guard, place: FoggedField(map));
        Assert.Equal(before, actual: Facts(scout));
        GiveSite(map, site: site, player: PlayerId.Player3);
        Assert.Equal(before, actual: Facts(scout));
        Put(map, sprite: Raise(map, player: s_enemy, isConcealed: false), place: post);
        Assert.Equal(before, actual: Facts(scout));

        // A seat that starts with the saved record knows the same.
        SeatSightings record = JsonSerializer.Deserialize<SeatSightings>(JsonSerializer.Serialize(scout.Sightings))!;
        Assert.Equal(before, actual: Facts(new SeatScout(map, seat: s_seat, previous: record)));

        // A look at the place shows the difference and ends the sighting of the guards.
        HexPosition beside = HexGeometry.CenterHexNumberToHex(post.X, post.Y, hexNumber: 1);
        Put(map, sprite: outpost, place: new MapCoordinate(beside.X, Y: beside.Y, MapLevel: post.MapLevel));
        string[] after = Facts(scout);
        Assert.NotEqual(before, actual: after);
        string renewed = Assert.Single(after, line => line.StartsWith($"{name} ", comparisonType: StringComparison.Ordinal));
        Assert.Contains($"{map.Players[PlayerId.Player3].GetName()}", renewed);
        Assert.Contains("seen now, no army seen inside", renewed);
        Assert.Contains(after, static line => line.Contains("went away, last seen day 1", comparisonType: StringComparison.Ordinal));
        map.Day = 9;
        Assert.DoesNotContain(Facts(scout), static line => line.Contains("went away", comparisonType: StringComparison.Ordinal));
    });

    // Terra lost the line of an army of six that stood near its mine, because others took the mine in the same night.
    [InstalledCreateFact]
    public Task AnArmyIsOnlyOverWhenTheSeatKnowsIt() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        Press(form, button: "Seat10Btn");
        StrategicMap map = form.UI.Engine.StrategicMap;
        map.Players.SetDiplomaticRelation(s_seat, otherPlayer: s_enemy, relation: DiplomaticRelation.War);

        // The outpost falls in its battle, and nobody looks at the land there anymore. One army watched, and the other one won with fewer units.
        (ArmyHexSprite outpost, _, MapCoordinate post, _) = Outpost(map);
        MapCoordinate[] near = [.. map.MapContainer[0].Fields.ToArray().Where(field => IsFree(map, field: field, terrain: TerrainType.Grass) && outpost.Army.CanPlace(field.HexX, field.HexY, mapLevel: 0))
            .Select(static field => field.MapCoordinate).Where(field => SeatScout.Distance(field, second: post) is 1 or 3)];
        MapCoordinate arena = near.First(field => SeatScout.Distance(field, second: post) == 1 && near.Any(other => SeatScout.Distance(other, second: field) == 4));
        MapCoordinate balcony = near.First(field => SeatScout.Distance(field, second: arena) == 4);
        ArmyHexSprite watcher = Raise(map, player: s_enemy, isConcealed: false), winner = RaiseStrong(s_enemy);
        Troop weakling = NewUnit(map, player: s_enemy, isWanted: static unit => unit.GetHitPoints() == 1 || unit.UnitLevel == 1);
        Assert.True(winner.Army.AddUnit(weakling));
        weakling.SetHitPoints(1);
        Put(map, sprite: watcher, place: balcony);
        Put(map, sprite: winner, place: arena);
        SeatScout scout = Watch(map);
        int watcherNumber = NumberAt(balcony), winnerNumber = NumberAt(arena);
        SeatGroup fallen = SeatGroup.Of(outpost.Army);
        Attack(outpost, target: winnerNumber);
        Assert.Equal(0, actual: scout.CountAlive(fallen.Units));
        string[] after = Facts(scout);
        Assert.True(map.FoggedForPlayer(balcony.X, balcony.Y, mapLevel: 0, player: s_seat));
        Assert.Contains(after, line => line.StartsWith($"E{watcherNumber} ", comparisonType: StringComparison.Ordinal) && line.Contains($"{SeatView.PlaceText(balcony)} last seen day 1", comparisonType: StringComparison.Ordinal));
        Assert.Contains(after, line => line.StartsWith($"E{winnerNumber} ", comparisonType: StringComparison.Ordinal) && line.Contains($"{SeatView.PlaceText(arena)} last seen day 1", comparisonType: StringComparison.Ordinal));
        Assert.Equal(SeatUnits.FindArmy(map, location: arena)!.Army.Units.Select(static troop => troop.GetHitPoints()), actual: scout.FindContact(winnerNumber)!.Units.Select(static unit => unit.HitPoints));

        // The army that fell is over, and the same battle ends nobody else.
        ArmyHexSprite avenger = RaiseStrong(s_seat);
        Put(map, sprite: avenger, place: post);
        _ = Facts(scout);
        ArmyHexSprite victim = Raise(map, player: s_enemy, isConcealed: false);
        MapCoordinate other = near.First(field => SeatScout.Distance(field, second: post) == 1 && SeatScout.Distance(field, second: arena) == 2 && SeatScout.Distance(field, second: balcony) > 2);
        Put(map, sprite: SeatUnits.FindArmy(map, location: arena)!, place: FoggedField(map));
        Put(map, sprite: victim, place: other);
        _ = Facts(scout);
        int victimNumber = NumberAt(other);
        Attack(avenger, target: victimNumber);
        after = Facts(scout);
        Assert.Null(scout.FindContact(victimNumber));
        Assert.DoesNotContain(after, line => line.StartsWith($"E{victimNumber} ", comparisonType: StringComparison.Ordinal));
        Assert.Contains(after, line => line.StartsWith($"E{watcherNumber} ", comparisonType: StringComparison.Ordinal) && line.Contains("seen now", comparisonType: StringComparison.Ordinal));
        Assert.True(scout.FindContact(winnerNumber) is { HasLeft: true });

        // A journey that stopped for an army says what became of it, because the view has no line for it anymore.
        ArmyHexSprite guest = Raise(map, player: s_enemy, isConcealed: false), host = SeatUnits.FindArmy(map, location: balcony)!;
        Put(map, sprite: guest, place: arena);
        _ = Facts(scout);
        int guestNumber = NumberAt(arena);
        SeatGroup travelers = SeatGroup.Of(map.Players[s_seat].Armies[0]);
        string alarm = SeatScout.AlarmStop(scout.FindContact(guestNumber)!).Text;
        scout.Keep(new SeatJourney { Group = travelers, Target = new SeatTarget("the land", Place: post), Place = scout.FindUnits(travelers.Units)!.Value, KnownArmies = [], StopReason = alarm, StopContact = guestNumber });
        Assert.True(host.Army.AddUnit(guest.Army.Units[0]));
        guest.Owner = null;
        Assert.Contains(Facts(scout), line => line.Contains($"{alarm} It is a part of E{watcherNumber} now.", comparisonType: StringComparison.Ordinal));

        int NumberAt(MapCoordinate place) => Assert.Single(scout.Contacts, contact => contact.IsSeen && contact.Place == place).Number;

        void Attack(ArmyHexSprite attacker, int target)
        {
            string handle = $"{SeatGroup.Of(attacker.Army).Name}.attack.E{target}";
            _ = Carry(form, scout: scout, offer: Assert.Single(SeatView.Read(scout, play: 1, decision: 1).Offers, offer => offer.Handle == handle));
        }

        ArmyHexSprite RaiseStrong(PlayerId player)
        {
            ArmyHexSprite army = new(null) { Holder = map };
            army.Army.SetPlayer(player);
            for (int i = 0; i < 4; i++)
            {
                Assert.True(army.Army.AddUnit(NewUnit(map, player: player, isWanted: static unit => unit.GetAttack() >= 6 && unit.GetHitPoints() >= 12 && unit.MoveTypes.Contains(MoveTypes.Walking))));
            }

            return army;
        }
    });

    // A battle proves the end of the units that fought in it. Another army of the same player at the same field proves nothing.
    [InstalledCreateFact]
    public Task ABattleAtTheFieldOfARememberedArmyEndsOnlyItsFighters() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        Press(form, button: "Seat10Btn");
        StrategicMap map = form.UI.Engine.StrategicMap;
        map.Players.SetDiplomaticRelation(s_seat, otherPlayer: s_enemy, relation: DiplomaticRelation.War);
        (ArmyHexSprite outpost, _, MapCoordinate post, _) = Outpost(map);
        MapCoordinate arena = new SeatLand(Watch(map)).NeighborsOf(post).First(field => SeatScout.Distance(field, second: post) == 1);
        Hide(outpost);
        SeatScout scout = Watch(map);

        // The riders leave out of sight, and an archer falls at their last field before the seat looks there again.
        ArmyHexSprite riders = RaiseNamed(s_enemy, name: "Goblin Wyvern Rider", count: 3), archer = RaiseNamed(s_enemy, name: "Orc Archer", count: 1);
        int number = Remember(riders);
        Hide(riders);
        FallAtArena(archer);
        Assert.True(scout.FindContact(number) is { IsSeen: false, HasLeft: true, Units.Count: 3 });

        // A part of a remembered army falls there. The rest stays a contact.
        number = Remember(riders);
        ArmyHexSprite part = new(null) { Holder = map };
        part.Army.SetPlayer(s_enemy);
        Assert.True(part.Army.AddUnit(riders.Army.Units[0]));
        Hide(riders);
        FallAtArena(part);
        Assert.True(scout.FindContact(number) is { IsSeen: false, HasLeft: true, Units.Count: 2 });

        // All of it falls there. The army is over, and the journey that it stopped says so. The record of a save knows the units too.
        number = Remember(riders);
        SeatGroup travelers = SeatGroup.Of(map.Players[s_seat].Armies[0]);
        SeatStop alarm = SeatScout.AlarmStop(scout.FindContact(number)!);
        scout.Keep(new SeatJourney { Group = travelers, Target = new SeatTarget("the land", Place: post), Place = scout.FindUnits(travelers.Units)!.Value, KnownArmies = [], StopReason = alarm.Text, StopContact = number });
        scout = new SeatScout(map, seat: s_seat, previous: JsonSerializer.Deserialize<SeatSightings>(JsonSerializer.Serialize(scout.Sightings)));
        Hide(riders);
        FallAtArena(riders);
        Assert.Null(scout.FindContact(number));
        Assert.Equal($"{alarm.Text} It fell.", actual: Assert.Single(scout.Journeys).StopText);

        // The seat looks at the field again and sees somebody else there. That is a new army, and the old one went away.
        ArmyHexSprite flock = RaiseNamed(s_enemy, name: "Goblin Wyvern Rider", count: 3), guard = RaiseNamed(s_enemy, name: "Orc Archer", count: 2);
        number = Remember(flock);
        Hide(flock);
        Put(map, sprite: guard, place: arena);
        Put(map, sprite: outpost, place: post);
        scout.Observe();
        Assert.NotEqual(number, actual: NumberAtArena());
        Assert.True(scout.FindContact(number) is { IsSeen: false, HasLeft: true, Units.Count: 3 });

        int NumberAtArena() => Assert.Single(scout.Contacts, contact => contact.IsSeen && contact.Place == arena).Number;

        void Hide(ArmyHexSprite army) => Put(map, sprite: army, place: FoggedField(map));

        int Remember(ArmyHexSprite army)
        {
            Put(map, sprite: army, place: arena);
            Put(map, sprite: outpost, place: post);
            scout.Observe();
            int number = NumberAtArena();
            Hide(outpost);
            scout.Observe();
            Assert.True(scout.FindContact(number) is { IsSeen: false, HasLeft: false });
            return number;
        }

        // Other eyes give the order, so the scout of the test sees only the field after the battle and the event list.
        void FallAtArena(ArmyHexSprite army)
        {
            ArmyHexSprite avenger = RaiseNamed(s_seat, name: "Goblin Wyvern Rider", count: 4);
            army.Army.Units.ToList().ForEach(static troop => troop.SetHitPoints(1));
            Put(map, sprite: army, place: arena);
            Put(map, sprite: avenger, place: post);
            SeatScout eyes = Watch(map);
            int target = Assert.Single(eyes.Contacts, contact => contact.Place == arena).Number;
            string handle = $"{SeatGroup.Of(avenger.Army).Name}.attack.E{target}";
            SeatGroup fallen = SeatGroup.Of(army.Army), winners = SeatGroup.Of(avenger.Army);
            _ = Carry(form, scout: eyes, offer: Assert.Single(SeatView.Read(eyes, play: 1, decision: 1).Offers, offer => offer.Handle == handle));
            Assert.DoesNotContain(map.Players[s_enemy].Armies, other => fallen.Units.Any(unit => other.Units.FindId(unit.Id) is not null));
            scout.Observe();
            Hide(map.Players[s_seat].Armies.First(own => winners.Units.Any(unit => own.Units.FindId(unit.Id) is not null)).FindArmyHexSprite()!);
        }

        ArmyHexSprite RaiseNamed(PlayerId player, string name, int count)
        {
            ArmyHexSprite army = new(null) { Holder = map };
            army.Army.SetPlayer(player);
            for (int i = 0; i < count; i++)
            {
                Assert.True(army.Army.AddUnit(NewUnit(map, player: player, isWanted: unit => unit.GetName() == name)));
            }

            return army;
        }
    });

    [InstalledCreateFact]
    public Task AUnitThatHidesChangesNoWordAndNoOffer() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        map.Players.SetDiplomaticRelation(s_seat, otherPlayer: s_enemy, relation: DiplomaticRelation.War);
        (ArmyHexSprite outpost, PlayerStructure site, MapCoordinate post, _) = Outpost(map);
        GiveSite(map, site: site, player: s_enemy);

        // In sight and three fields away: one army that shows itself, and a second one that hides.
        MapCoordinate[] places = [.. map.MapContainer[0].Fields.ToArray().Where(field => IsFree(map, field: field, terrain: TerrainType.Grass) && outpost.Army.CanPlace(field.HexX, field.HexY, mapLevel: 0))
            .Select(static field => field.MapCoordinate).Where(field => SeatScout.Distance(field, second: post) == 3 && SeatScout.Distance(field, second: PlaceOf(site)) > 1)];
        ArmyHexSprite visible = Raise(map, player: s_enemy, isConcealed: false);
        Put(map, sprite: visible, place: places[0]);
        SeatScout scout = Watch(map);
        string[] before = Facts(scout);
        Assert.Contains(before, line => line.Contains(".attack.E", comparisonType: StringComparison.Ordinal));
        Assert.Contains(before, static line => line.Contains("no army seen inside", comparisonType: StringComparison.Ordinal));
        Assert.True(visible.Army.AddUnit(NewUnit(map, player: s_enemy, isConcealed: true)));
        Assert.Equal(before, actual: Facts(scout));
        ArmyHexSprite hidden = Raise(map, player: s_enemy, isConcealed: true);
        Put(map, sprite: hidden, place: places[^1]);
        Assert.True(hidden.Army.FullyConcealed);
        Assert.Equal(before, actual: Facts(scout));

        // Beside the outpost it is seen, and the offers change.
        MapCoordinate beside = HexGeometry.CenterHexNumberToHex(post.X, post.Y, hexNumber: 4) is var (x, y) ? new MapCoordinate(x, Y: y, MapLevel: 0) : default;
        Put(map, sprite: hidden, place: beside);
        Assert.Contains(Facts(scout).Except(before), line => line.Contains(SeatView.PlaceText(beside), comparisonType: StringComparison.Ordinal) && line.StartsWith('E'));
        Assert.True(outpost.Army.Units.Count != 0);
    });

    [InstalledCreateFact]
    public Task ADaysOrderStopsWhenAnEnemyComesNear() => RunAlone(static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        string offer = LongestWay(rival.Status.View);
        rival.Send(form, reply: Reply(request, orders: $$"""{"offer":"{{offer}}","units":[1]},{"offer":"END"}"""));
        Press(form, button: "Seat00Btn");

        // The scout walks some fields, and then a strong army stands beside its way.
        Troop scout = map.Players[s_seat].Armies.SelectMany(static army => army.Units).First(static troop => troop.GetName() == "Elven Scout");
        RunUntil(form, () => scout.MovePoints < 30);
        map.Players.SetDiplomaticRelation(s_seat, otherPlayer: s_enemy, relation: DiplomaticRelation.War);
        MapCoordinate place = PlaceOf(map, troop: scout);
        MapField near = map.MapContainer[0].Fields.ToArray().First(field => IsFree(map, field: field, terrain: TerrainType.Grass) && SeatScout.Distance(field.MapCoordinate, second: place) == 3 && !map.FoggedForPlayer(field.HexX, field.HexY, mapLevel: 0, player: s_seat));
        Put(map, sprite: Raise(map, player: s_enemy, isConcealed: false), place: near.MapCoordinate);
        RunUntil(form, () => rival.Status.Request is { } next && next != request);
        Assert.Equal([SeatOrderState.Stopped, SeatOrderState.Stopped], rival.States);
        Assert.Matches($"^E[0-9]+ came near, at {near.HexX},{near.HexY}\\.$", rival.Status.LastOrders[0].Reason);
        Assert.Equal(1, map.Day);
        Assert.True(scout.MovePoints > 0);
        Assert.Contains(rival.Status.View, line => line.Contains($"{near.HexX},{near.HexY},0 seen now", comparisonType: StringComparison.Ordinal));
    });

    [InstalledCreateFact]
    public Task AWayOfSeveralDaysGoesOnAtTheEndOfEachTurn() => RunAlone(static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Press(form, button: "Seat00Btn");
        SeatPlay play = form.SeatWatch!.Play!;
        Assert.False(play.IsPaused);

        // The seat learns the land around its town, so the ways get longer.
        _ = map.ExploreArea(98, 100, mapLevel: 0, player: s_seat, range: 20);
        rival.Send(form, reply: Reply(request, orders: """{"offer":"END"}"""));
        string first = WaitForDay(2);

        // The ram has the shortest day. The leader and the others stay.
        string offer = LongestWay(rival.Status.View);
        rival.Send(form, reply: Reply(first, orders: $$"""{"offer":"{{offer}}","units":[2]},{"offer":"END"}"""));
        Troop ram = map.Players[s_seat].Armies.SelectMany(static army => army.Units).First(static troop => troop.GetName() == "Battering Ram");
        string second = WaitForDay(3);
        MapCoordinate firstNight = PlaceOf(map, troop: ram);
        Assert.NotEqual(PlaceOf(map, troop: map.Players[s_seat].Leader!), actual: firstNight);
        string line = Assert.Single(rival.Status.View, static line => line.StartsWith("Battering Ram on the way to", comparisonType: StringComparison.Ordinal));
        Assert.Contains("planned arrival day", line);

        // The end of the next turn walks the next part, and no order names the ram.
        rival.Send(form, reply: Reply(second, orders: """{"offer":"END"}"""));
        string third = WaitForDay(4);
        Assert.NotEqual(firstNight, actual: PlaceOf(map, troop: ram));

        // The seat stops the journey, or the ram has arrived.
        MapCoordinate secondNight = PlaceOf(map, troop: ram);
        string? stop = rival.Status.Offers.FirstOrDefault(static handle => handle.EndsWith(".stop", comparisonType: StringComparison.Ordinal));
        rival.Send(form, reply: Reply(third, orders: stop is null ? """{"offer":"END"}""" : $$"""{"offer":"{{stop}}"},{"offer":"END"}"""));
        _ = WaitForDay(5);
        Assert.Equal(secondNight, actual: PlaceOf(map, troop: ram));
        Assert.DoesNotContain(rival.Status.View, static line => line.Contains("on the way to", comparisonType: StringComparison.Ordinal));

        string WaitForDay(int day)
        {
            for (int i = 0; i < FrameLimit && !(rival.Status.Day == day && rival.Status.Request is not null); i++)
            {
                form.UI.NewTurnDialog.Window.Visible = false;
                Run(form, count: 1);
            }

            Assert.Equal(day, actual: rival.Status.Day);
            return rival.Status.Request!;
        }
    });

    [InstalledCreateFact]
    public Task OnlyAnAttackOrderStartsABattle() => RunAlone(static (form, rival) =>
    {
        string request = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Press(form, button: "Seat00Btn");
        string town = rival.Status.View.First(static line => line.StartsWith("P2 Town Knotwillow", comparisonType: StringComparison.Ordinal));
        Assert.Contains("Independents, seen now, E1 inside", town);

        // The order to go there ends beside the town, and nobody fights.
        rival.Send(form, reply: Reply(request, orders: """{"offer":"A92.go.P2"}"""));
        RunUntil(form, () => rival.Status.Request is { } next && next != request);
        Assert.Equal([SeatOrderState.Done], rival.States);
        Player player = map.Players[s_seat];
        MapCoordinate knotwillow = new(93, Y: 99, MapLevel: 0);
        Assert.NotEqual(knotwillow, actual: PlaceOf(map, troop: map.Players[s_seat].Leader!));
        Assert.Equal(PlayerId.Independent, SeatUnits.FindArmy(map, location: knotwillow)!.Army.Player);
        Assert.Equal(1, player.Structures.Count);

        string second = rival.Status.Request!;
        rival.Send(form, reply: Reply(second, orders: """{"offer":"A92.attack.E1"}"""));
        RunUntil(form, () =>
        {
            // The report of the battle belongs to the player.
            if (form.UI.FastBattleWindow.MainWindow.Visible)
            {
                form.UI.FastBattleWindow.CloseButClick();
            }

            return rival.Status.Request is { } next && next != second;
        });
        Assert.Equal([SeatOrderState.Done], rival.States);
        Assert.StartsWith("Won.", rival.Status.LastOrders[0].Reason);
        Assert.Equal(knotwillow, actual: PlaceOf(map, troop: map.Players[s_seat].Leader!));
        Assert.Equal(2, player.Structures.Count);
        Assert.DoesNotContain(rival.Status.View, static line => line.StartsWith("E1 ", comparisonType: StringComparison.Ordinal));
    });

    [InstalledCreateFact]
    public Task TheViewTellsTheGoalAndTheLeader() => RunAlone(static (form, rival) =>
    {
        _ = rival.WaitForRequest(form);
        StrategicMap map = form.UI.Engine.StrategicMap;
        Assert.Contains("Scenario After the Fall. Objective: Conquer the map. Allied victory: Disabled.", collection: rival.Status.View);
        Assert.Contains("Leader Lundar", Assert.Single(rival.Status.View, static line => line.StartsWith("A92 ", comparisonType: StringComparison.Ordinal)));
        typeof(StrategicMap).GetProperty(nameof(StrategicMap.VictoryCondition))!.SetValue(map, value: StrategicMapVictoryCondition.AccumulateGold);
        typeof(StrategicMap).GetProperty(nameof(StrategicMap.VictoryGold))!.SetValue(map, value: 5_000);
        map.DayLimit = 60;
        string goal = Assert.Single(SeatView.Read(Watch(map), play: 1, decision: 1).Lines, static line => line.StartsWith("Scenario ", comparisonType: StringComparison.Ordinal));
        Assert.Contains("5000", goal);
        Assert.Contains("60", goal);
        Assert.DoesNotContain("Conquer", goal);

        // A scenario without leaders on the map takes the leader away on its first day.
        Assert.Contains("You lose the game when your leader dies.", rival.Status.View[0]);
        Assert.DoesNotContain(rival.Status.View, static line => line.Contains("No unit of yours can cast", comparisonType: StringComparison.Ordinal));
        map.Players[s_seat].Leader!.Owner = null;
        IReadOnlyList<string> lines = SeatView.Read(Watch(map), play: 1, decision: 1).Lines;
        Assert.Contains("no leader", lines[0]);
        Assert.Contains("lose with your last army", lines[0]);
        Assert.DoesNotContain(lines, static line => line.Contains("days for your leader", comparisonType: StringComparison.Ordinal));
        Assert.Contains("No unit of yours can cast", Assert.Single(lines, static line => line.StartsWith("Magic: ", comparisonType: StringComparison.Ordinal)));
    });
}

public abstract partial class SeatPlayTestBase
{
    private static readonly PlayerId s_seat = PlayerId.Player1;

    private protected static SeatScout Watch(StrategicMap map)
    {
        SeatScout scout = new(map, seat: s_seat);
        scout.Observe();
        return scout;
    }

    // The text, each offer, and the answer of the rules to each offer.
    private protected static string[] Facts(SeatScout scout)
    {
        scout.Observe();
        SeatView view = SeatView.Read(scout, play: 1, decision: 1);
        return [.. view.Lines, .. view.Offers.Select(offer => $"{offer.Handle}: {offer.Describe(offer.Units)} {offer.Refusal(scout, units: offer.Units)}")];
    }

    private protected static SeatUnit[] UnitsOf(Army army) => [.. army.Units.Select(static troop => new SeatUnit(troop.UnitId, Name: troop.GetName()))];

    private protected static MapCoordinate PlaceOf(PlayerStructure structure) => new(structure.HexX, Y: structure.HexY, MapLevel: structure.HexLevel);

    private protected static MapCoordinate PlaceOf(StrategicMap map, Troop troop) => map.Players[s_seat].Armies.First(army => army.Units.Contains(troop)).Location;

    // The offer of the first army for the unknown land with the latest arrival.
    private protected static string LongestWay(IEnumerable<string> view) => view.Last(static line => line.StartsWith("A92.go.U", comparisonType: StringComparison.Ordinal)).Split(' ')[0];

    // Changes the owner without the message of a capture, which only a running event writes.
    // Gives one order while the player plays the seat.
    private protected static SeatProgress Carry(MainForm form, SeatScout scout, SeatOffer offer)
    {
        Assert.Null(offer.Refusal(scout, units: offer.Units));
        scout.MarkOrder();
        SeatProgress progress = offer.Start(scout, units: offer.Units);
        RunUntilQuiet(form, () => !scout.Player.IsBusy);
        return progress.State == SeatOrderState.Running ? offer.Continue(scout, units: offer.Units, isWanted: true) : progress;
    }

    private protected static void GiveSite(StrategicMap map, PlayerStructure site, PlayerId player)
    {
        int day = map.Day;
        map.Day = 0;
        site.SetPlayer(player);
        map.Day = day;
    }

    private protected static void Put(StrategicMap map, ArmyHexSprite sprite, MapCoordinate place)
    {
        sprite.Army.TurnUnFogOff();
        Assert.True(map.PlaceHex(sprite, place.X, place.Y, mapLevel: place.MapLevel));
        sprite.Army.UpdateExploration();
        sprite.Army.UpdateUnfog();
    }

    private protected static bool IsFree(StrategicMap map, MapField field, TerrainType terrain)
        => field.TryGetTerrain() == terrain && field.FindArmyHexSprite() is null && field.FindNoneTransparentHexSprite<Structure>() is null && field.HexX is > 8 && field.HexY is > 8
            && field.HexX < map.MapContainer.Width - 8 && field.HexY < map.MapContainer.Height - 8;

    private protected static MapCoordinate FoggedField(StrategicMap map)
        => map.MapContainer[0].Fields.ToArray().First(field => IsFree(map, field: field, terrain: TerrainType.Grass) && map.Players[s_seat].Armies[0].CanPlace(field.HexX, field.HexY, mapLevel: 0) && map.FoggedForPlayer(field.HexX, field.HexY, mapLevel: 0, player: s_seat)).MapCoordinate;

    // An army of the seat without a gift to see what hides, two fields from a site that lies far from home, and a place for it far from both.
    private protected static (ArmyHexSprite Outpost, PlayerStructure Site, MapCoordinate Post, MapCoordinate Away) Outpost(StrategicMap map)
    {
        ArmyHexSprite outpost = Raise(map, player: s_seat, isConcealed: false);
        MapCoordinate home = map.Players[s_seat].Armies.First(army => army != outpost.Army).Location;
        MapField[] fields = [.. map.MapContainer[0].Fields.ToArray().Where(field => IsFree(map, field: field, terrain: TerrainType.Grass) && outpost.Army.CanPlace(field.HexX, field.HexY, mapLevel: 0))];
        foreach (PlayerStructure site in Enumerable.Range(0, count: map.StructureControl.Count).Select(index => map.StructureControl[index]).OfType<PlayerStructure>())
        {
            if (site is City || site.HexLevel != 0 || SeatScout.Distance(PlaceOf(site), second: home) < 20 || SeatUnits.FindArmy(map, location: PlaceOf(site)) is not null)
            {
                continue;
            }

            MapField? post = Array.Find(fields, field => SeatScout.Distance(field.MapCoordinate, second: PlaceOf(site)) == 2
                && Enumerable.Range(1, count: HexGeometry.NeighborCount).All(number => HexGeometry.CenterHexNumberToHex(field.HexX, field.HexY, hexNumber: number) is var (x, y) && fields.Contains(map.MapContainer[0].GetField(x, y))));
            MapField? away = Array.Find(fields, field => SeatScout.Distance(field.MapCoordinate, second: PlaceOf(site)) > 20 && SeatScout.Distance(field.MapCoordinate, second: home) > 20);
            if (post is not null && away is not null)
            {
                Put(map, sprite: outpost, place: post.MapCoordinate);
                return (outpost, site, post.MapCoordinate, away.MapCoordinate);
            }
        }

        throw new InvalidOperationException("The map has no such site.");
    }

    // Lets an errand give its commands while the player plays the seat.
    private protected static SeatProgress Walk(MainForm form, SeatScout scout, SeatErrand errand)
    {
        for (int i = 0; i < FrameLimit; i++)
        {
            scout.Observe();
            SeatProgress progress = errand.Next();
            if (progress.State != SeatOrderState.Running)
            {
                return progress;
            }

            Run(form, count: 1);
            RunUntil(form, () =>
            {
                CloseNotices(form);
                return !scout.Player.IsBusy;
            });
        }

        throw new InvalidOperationException("The units do not arrive.");
    }
}
