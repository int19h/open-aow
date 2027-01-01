using Aow.Formats;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.UI.Dialogs;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Terrain;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>Issue 676: failed moves restore armies, avoid fire, and leave occupied hexes without merging armies.</summary>
public sealed class StormMoveFailure676Tests(ITestOutputHelper output) : StormFinish676TestBase(output)
{
    // A move that fails on its way frees the army, and the next army that comes to its hex joins it.
    [InstalledCreateFact]
    public Task AMoveThatFailsFreesItsArmy() => RunAlone(static (form, report) =>
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        PlayerId human = map.SeatedPlayer!.Value;
        ArmyHexSprite army = PlaceArmy(map, player: human, troop: null);
        MapCoordinate start = army.Location;
        MapCoordinate next = start with { X = (sbyte)(start.X + 1) };
        FailingMove failing = new() { Holder = map };
        Move(map, army, move: failing, start, target: next);
        Run(form, count: 60);
        _ = report.AppendLine($"failed {failing.FailureCount} times, army at {army.Location}, mode {army.Army.Mode}, moving {army.Moving()}");
        Assert.Equal(1, actual: failing.FailureCount);

        ArmyHexSprite other = new(null) { Holder = map };
        other.Army.SetPlayer(human);
        Assert.True(other.Army.AddUnit(NewWalker(map, player: human)));
        Assert.True(map.PlaceHex(other, next.X, next.Y, mapLevel: 0));
        Move(map, army: other, move: new MoveArmyTokenEvent(null) { Holder = map }, start: next, target: start);
        Run(form, count: 60);
        int armyCount = map.MapContainer.GetField(start.X, start.Y, start.MapLevel).HexSpriteList.OfType<ArmyHexSprite>().Distinct().Count();
        _ = report.AppendLine($"armies on the hex {armyCount}, units {map.MapContainer.GetField(start.X, start.Y, start.MapLevel).FindArmyHexSprite()?.Army.Units.Count}");
        Assert.Equal(1, actual: armyCount);
        Assert.False(army.Moving());
    });

    // The move splits the army on its hex before it starts. The units that move join the others again when it fails.
    [InstalledCreateFact]
    public Task AMoveThatFailsJoinsItsSplitArmyAgain() => RunAlone(static (form, report) =>
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        PlayerId human = map.SeatedPlayer!.Value;
        ArmyHexSprite army = PlaceArmy(map, player: human, troop: null);
        Assert.True(army.Army.AddUnit(NewWalker(map, player: human)));
        MapCoordinate start = army.Location;
        MapCoordinate next = start with { X = (sbyte)(start.X + 1) };
        FailingMove failing = new() { Holder = map };
        Move(map, army, move: failing, start, target: next, selection: 1);
        Run(form, count: 60);
        Assert.Equal(1, actual: failing.FailureCount);
        ArmyHexSprite[] armies = [.. ArmiesOn(map, location: start)];
        _ = report.AppendLine($"units of the armies on the hex: {string.Join(", ", values: armies.Select(static sprite => $"{sprite.Army.Units.Count} mode {sprite.Army.Mode}"))}");
        ArmyHexSprite joined = Assert.Single(armies);
        Assert.Equal(2, actual: joined.Army.Units.Count);
        Assert.False(joined.Army.Mode.Contains(ArmyModes.Moving));

        Move(map, army: joined, move: new MoveArmyTokenEvent(null) { Holder = map }, start, target: next);
        Run(form, count: 60);
        Assert.Empty(ArmiesOn(map, location: start));
        Assert.Equal(2, actual: Assert.Single(ArmiesOn(map, location: next)).Army.Units.Count);
    });

    // An army crosses the hex of an ally and fails there. The two never become one army, also when the alliance ends
    // on the way or when the units of the ally become independent. A hex has room for one army, so the mover goes back.
    [InstalledCreateFact]
    public Task AMoveThatFailsOnTheHexOfAnotherPlayerTakesNoArmy() => RunAlone(static (form, report) =>
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        PlayerId human = map.SeatedPlayer!.Value;
        PlayerId other = OtherPlayer(map);
        List<string> results = [];
        List<string> expected = [];
        foreach ((string label, PlayerId? owner, DiplomaticRelation relation) in new (string, PlayerId?, DiplomaticRelation)[] { ("ally", other, DiplomaticRelation.Alliance), ("enemy", other, DiplomaticRelation.War), ("independent", PlayerId.Independent, DiplomaticRelation.Alliance) })
        {
            map.Players.SetDiplomaticRelation(human, otherPlayer: other, relation: DiplomaticRelation.Alliance);
            ArmyHexSprite army = PlaceArmy(map, player: human, troop: null);
            (MapCoordinate start, MapCoordinate middle, MapCoordinate target) = Line(army);
            ArmyHexSprite resting = PlaceArmyAt(map, player: other, place: middle);
            CrossingMove move = new()
            {
                Holder = map,
                OnTheWay = () =>
                {
                    map.Players.SetDiplomaticRelation(human, otherPlayer: other, relation: relation);
                    resting.Army.SetPlayer(owner);
                    throw new InvalidOperationException("no move");
                },
            };
            Cross(map, army, move: move, start, middle, target);
            Run(form, count: 100);
            results.Add($"{label}: {move.StopCount} start {Describe(map, location: start)} middle {Describe(map, location: middle)}");
            expected.Add($"{label}: 1 start {human}/1/None middle {owner}/1/None");
            _ = report.AppendLine(results[^1]);
            foreach (ArmyHexSprite left in ArmiesOn(map, location: start).Concat(ArmiesOn(map, location: middle)).ToList())
            {
                left.Dispose();
            }
        }

        Assert.Equal(expected, actual: results);
    });

    // Afterwards both armies obey as before, and the mover can cross the hex of the ally.
    [InstalledCreateFact]
    public Task ArmiesMoveAgainAfterAFailureOnTheHexOfAnAlly() => RunAlone(static (form, report) =>
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        PlayerId human = map.SeatedPlayer!.Value;
        PlayerId ally = OtherPlayer(map);
        map.Players.SetDiplomaticRelation(human, otherPlayer: ally, relation: DiplomaticRelation.Alliance);
        ArmyHexSprite army = PlaceArmy(map, player: human, troop: null);
        Assert.True(army.Army.AddUnit(NewWalker(map, player: human)));
        (MapCoordinate start, MapCoordinate middle, MapCoordinate target) = Line(army);
        _ = PlaceArmyAt(map, player: ally, place: middle);
        CrossingMove failing = new() { Holder = map, OnTheWay = static () => throw new InvalidOperationException("no move") };
        Cross(map, army, move: failing, start, middle, target, selection: 1);
        Run(form, count: 100);
        _ = report.AppendLine($"after the failure: start {Describe(map, location: start)} middle {Describe(map, location: middle)}");
        Assert.Equal(1, actual: failing.StopCount);
        Assert.Equal($"{human}/2/None", actual: Describe(map, location: start));
        Assert.Equal($"{ally}/1/None", actual: Describe(map, location: middle));

        Cross(map, army: Assert.Single(ArmiesOn(map, location: start)), move: new ArmyCombatMoveTokenEvent(null) { Holder = map }, start, middle, target);
        Run(form, count: 100);
        _ = report.AppendLine($"after the crossing: start {Describe(map, location: start)} middle {Describe(map, location: middle)} target {Describe(map, location: target)}");
        Assert.Equal($"{human}/2/None", actual: Describe(map, location: target));
        Assert.Equal($"{ally}/1/None", actual: Describe(map, location: middle));

        MoveArmyTokenEvent move = new(null) { Holder = map };
        Assert.True(move.Setup(Assert.Single(ArmiesOn(map, location: middle)), units: TroopSelection.All(Assert.Single(ArmiesOn(map, location: middle)).Army), path: [new PathStep(Location: start, MoveCost: 0), new PathStep(Location: middle, MoveCost: 0)], mode: ArmyMoveModes.None));
        map.TokenManager.TokenExecutor.AddSystemEvent(move);
        Run(form, count: 100);
        Assert.Equal($"{ally}/1/None", actual: Describe(map, location: start));
        Assert.Equal("", actual: Describe(map, location: middle));
    });

    // Eight units are a full army. A ninth one that fails on their hex stays its own army, and a save has them all.
    [InstalledCreateFact]
    public Task AMoveThatFailsOnTheHexOfAFullArmyGoesBack() => RunAlone(static (form, report) =>
    {
        UIContext ui = form.UI;
        StrategicMap map = ui.Engine.StrategicMap;
        PlayerId human = map.SeatedPlayer!.Value;
        ArmyHexSprite army = PlaceArmy(map, player: human, troop: null);
        (MapCoordinate start, MapCoordinate middle, MapCoordinate target) = Line(army);
        ArmyHexSprite full = PlaceArmyAt(map, player: human, place: middle);
        while (full.Army.Units.Count < 8)
        {
            Assert.True(full.Army.AddUnit(NewWalker(map, player: human)));
        }

        CrossingMove failing = new() { Holder = map, OnTheWay = static () => throw new InvalidOperationException("no move") };
        Cross(map, army, move: failing, start, middle, target);
        Run(form, count: 100);
        string before = $"start {Describe(map, location: start)} middle {Describe(map, location: middle)}";
        string name = SaveName(ui);
        ui.Engine.SaveHsm(name, progress: null, profile: GameProfile.WorldMap);
        Load(ui, name: name);
        string after = $"start {Describe(ui.Engine.StrategicMap, location: start)} middle {Describe(ui.Engine.StrategicMap, location: middle)}";
        _ = report.AppendLine($"before the save: {before}, loaded: {after}");
        Assert.Equal(1, actual: failing.StopCount);
        Assert.Equal($"start {human}/1/None middle {human}/8/None", actual: before);
        Assert.Equal(before, actual: after);
    });

    // The way back passes a fire. The army goes on to the hex behind it. Only a way with nothing but fire ends in one.
    [InstalledCreateFact]
    public Task AWayBackAvoidsFire() => RunAlone(static (form, report) =>
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        PlayerId human = map.SeatedPlayer!.Value;
        PlayerId ally = OtherPlayer(map);
        map.Players.SetDiplomaticRelation(human, otherPlayer: ally, relation: DiplomaticRelation.Alliance);
        (int x, int y) = FindFreeGrass(map);
        MapCoordinate center = new((sbyte)x, (sbyte)y, 0);
        MapCoordinate[] way = [center with { X = (sbyte)(x - 1) }, center, center with { X = (sbyte)(x + 1) }, center with { X = (sbyte)(x + 2) }];
        ArmyHexSprite army = PlaceArmyAt(map, player: human, place: way[0]);
        Troop walker = army.Army.Units[0];
        _ = PlaceArmyAt(map, player: ally, place: way[2]);
        List<string> results = [];
        foreach (MapCoordinate[] burning in new[] { new[] { way[1] }, [way[0], way[1]] })
        {
            int hitPoints = walker.GetHitPoints();
            CrossingMove failing = new()
            {
                Holder = map,
                OnTheWay = () =>
                {
                    foreach (MapCoordinate place in burning)
                    {
                        Assert.NotNull(map.Engine.GamePack.FireControl.PlaceFire(place.X, place.Y, mapLevel: place.MapLevel, fireType: FireType.Large));
                    }

                    throw new InvalidOperationException("no move");
                },
            };
            Cross(map, army, move: failing, way: way);
            Run(form, count: 150);
            Assert.Equal(1, actual: failing.StopCount);
            results.Add($"{burning.Length} fires: {string.Join(", ", values: way.Select(place => $"[{Describe(map, location: place)}]"))}");
            _ = report.AppendLine($"{results[^1]}, hit points {hitPoints} to {walker.GetHitPoints()}");
            if (burning.Length == 1)
            {
                Assert.Equal(hitPoints, actual: walker.GetHitPoints());
                map.MapContainer.GetField(center.X, center.Y, center.MapLevel).HexSpriteList.OfType<Fire>().First().Dispose();
            }
        }

        Assert.Equal([$"1 fires: [{human}/1/None], [], [{ally}/1/None], []", $"2 fires: [], [{human}/1/None], [{ally}/1/None], []"], actual: results);
    });

    [InstalledCreateFact]
    public Task AMoveThatFailsWithoutAWayBackTakesAFreeHex() => RunAlone(static (form, report) =>
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        PlayerId human = map.SeatedPlayer!.Value;
        PlayerId ally = OtherPlayer(map);
        map.Players.SetDiplomaticRelation(human, otherPlayer: ally, relation: DiplomaticRelation.Alliance);
        ArmyHexSprite army = PlaceArmy(map, player: human, troop: null);
        Troop walker = army.Army.Units[0];
        (MapCoordinate start, MapCoordinate middle, MapCoordinate target) = Line(army);
        _ = PlaceArmyAt(map, player: ally, place: middle);
        CrossingMove failing = new()
        {
            Holder = map,
            OnTheWay = () =>
            {
                _ = PlaceArmyAt(map, player: ally, place: start);
                throw new InvalidOperationException("no move");
            },
        };
        Cross(map, army, move: failing, start, middle, target);
        Run(form, count: 100);
        MapCoordinate place = walker.Location;
        _ = report.AppendLine($"start {Describe(map, location: start)} middle {Describe(map, location: middle)} walker at {place} {Describe(map, location: place)}");
        Assert.Equal(1, actual: failing.StopCount);
        Assert.Equal($"{ally}/1/None", actual: Describe(map, location: start));
        Assert.Equal($"{ally}/1/None", actual: Describe(map, location: middle));
        Assert.Equal($"{human}/1/None", actual: Describe(map, location: place));
        Assert.Equal(1, actual: HexGeometry.DeltaHexToRadius(middle.X, middle.Y, place.X, place.Y));
    });

    // A guard. The test puts an enemy on the free hex behind the ally, and the move ends early without an error.
    [InstalledCreateFact]
    public Task AMoveThatIsBlockedOnTheHexOfAnAllyTakesNoArmy() => RunAlone(static (form, report) => PlayBlocked(form, report, isCombat: false));

    // The same guard for a move that can fight. No path of the game attacks from the hex of an ally.
    [InstalledCreateFact]
    public Task ABattleFromTheHexOfAnAllyTakesNoArmy() => RunAlone(static (form, report) => PlayBlocked(form, report, isCombat: true));

    // The army is gone when its move fails. The error of the move leaves, and not one of the cleanup.
    [InstalledCreateFact]
    public Task AMoveThatFailsWithoutItsArmyKeepsItsError() => RunAlone(static (form, report) =>
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        ArmyHexSprite army = PlaceArmy(map, player: map.SeatedPlayer!.Value, troop: null);
        MapCoordinate start = army.Location;
        FailingMove failing = new() { Holder = map, RemovedArmy = army };
        Move(map, army, move: failing, start, target: start with { X = (sbyte)(start.X + 1) });
        Run(form, count: 60);
        _ = report.AppendLine($"error: {failing.Error}");
        Assert.Equal(1, actual: failing.FailureCount);
        Assert.Equal("no move", actual: failing.Error?.Message);
    });
}
