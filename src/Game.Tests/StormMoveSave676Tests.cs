using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using Aow.Engine;
using Aow.Engine.Collections;
using Aow.Formats;
using Aow.Formats.Tree;
using Aow.Game.Audio;
using Aow.Game.Combat;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Draw.Animations;
using Aow.Game.Draw.Images;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Net;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;
using Aow.Game.World.Terrain;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>Issue 676: MoveSave in the whole game.</summary>
public sealed class StormMoveSave676Tests(ITestOutputHelper output) : StormFinish676TestBase(output)
{
    [InstalledCreateFact]
    public Task TheSaveOfTheExitKeepsAnArmyOnTheHexOfAnotherOne() => RunAlone(static (form, report) =>
    {
        UIContext ui = form.UI;
        PlayerId human = ui.Engine.StrategicMap.SeatedPlayer!.Value;
        PlayerId other = OtherPlayer(ui.Engine.StrategicMap);
        List<string> failures = [];
        foreach ((string label, PlayerId mover, int moverCount, int selection, PlayerId resting, int restingCount, int stopIndex) in new[]
        {
            ("the hex of an ally", human, 1, 255, other, 1, 1),
            ("the hex of an ally, a part of the army", human, 3, 1, other, 8, 1),
            ("an ally on the hex of the player", other, 2, 255, human, 3, 1),
            ("an own army with room", human, 2, 255, human, 3, 1),
            ("a full own army", human, 1, 255, human, 8, 1),
            ("a part of an army over an own army", human, 3, 1, human, 2, 1),
            ("a part of an army beside the rest", human, 3, 1, other, 1, 2),
            ("independent armies", PlayerId.Independent, 2, 255, PlayerId.Independent, 8, 1),
        })
        {
            StrategicMap map = ui.Engine.StrategicMap;
            map.Players.SetDiplomaticRelation(human, otherPlayer: other, relation: DiplomaticRelation.Alliance);
            ArmyHexSprite army = PlaceArmy(map, player: mover, troop: null);
            (MapCoordinate start, MapCoordinate middle, MapCoordinate target) = Line(army);
            Fill(army, count: moverCount);
            Fill(PlaceArmyAt(map, player: resting, place: middle), count: restingCount);
            WaitingMove move = new(stopIndex) { Holder = map };
            Cross(map, army, move: move, way: [start, middle, target], selection: selection);
            Run(form, count: 100);
            string places = $"start [{Describe(map, location: start)}] middle [{Describe(map, location: middle)}]";
            Dictionary<int, string> before = ListUnits(map);

            // The question of the exit, answered with yes. The game has a name, so the save asks no more.
            map.FileName = SaveName(ui);
            MessageEventLog yes = new(null, holder: map);
            _ = yes.Yes();
            map.PlayerControl.SaveGameOnExitCallback(yes);
            Assert.True(map.ExitPending);
            Load(ui, name: map.FileName);
            map = ui.Engine.StrategicMap;
            Dictionary<int, string> after = ListUnits(map);
            List<ArmyHexSprite> armies = [.. ListArmies(map)];
            List<ArmyHexSprite> beside = [.. armies.Where(sprite => HexGeometry.DeltaHexToRadius(sprite.HexX, sprite.HexY, middle.X, middle.Y) <= 2 && sprite.HexLevel == 0)];
            _ = report.AppendLine($"{label}: {places}, {before.Count} units, loaded {string.Join(", ", values: beside.Select(sprite => $"{sprite.HexX - start.X},{sprite.HexY - start.Y} [{sprite.Army.Player}/{sprite.Army.Units.Count}/{sprite.Army.Mode}]"))}, {after.Count} units");
            if (!move.IsWaiting || ArmiesOn(map, location: middle).Count() > 1)
            {
                failures.Add($"{label}: the move is not in the middle, or two armies share a hex after the load");
            }

            failures.AddRange(before.Where(unit => !after.TryGetValue(unit.Key, out string? player) || player != unit.Value).Select(unit => $"{label}: unit {unit.Key} of player {unit.Value} is lost"));
            if (armies.GroupBy(static sprite => sprite.Owner).Any(static group => group.Count() > 1))
            {
                failures.Add($"{label}: a hex has two armies");
            }

            foreach (ArmyHexSprite sprite in beside)
            {
                sprite.Dispose();
            }
        }

        Assert.Empty(failures);

        void Fill(ArmyHexSprite army, int count)
        {
            while (army.Army.Units.Count < count)
            {
                Assert.True(army.Army.AddUnit(NewWalker(ui.Engine.StrategicMap, player: army.Army.Player!.Value)));
            }
        }
    });

    // The garrison was standing in its town. The other army was walking onto that hex when the player left.
    // After the load the garrison keeps the town and the walker stands beside it (issue 688).
    [InstalledCreateFact]
    public Task ALoadedMoveLeavesTheRestingArmyOnTheHex() => RunAlone(static (form, report) =>
    {
        UIContext ui = form.UI;
        StrategicMap map = ui.Engine.StrategicMap;
        City? town = null;
        ArmyHexSprite? garrison = null;
        MapCoordinate start = default;
        MapCoordinate beyond = default;
        for (int playerIndex = 1; town is null && playerIndex < map.Players.Count; playerIndex++)
        {
            PlayerId player = PlayerId.FromInt32(playerIndex);
            if (map.Players[player].Status != PlayerStatus.Playing)
            {
                continue;
            }

            foreach (City city in map.Players[player].Structures.OfType<City>())
            {
                if (city.Owner is null || city.HexLevel != 0)
                {
                    continue;
                }

                ArmyHexSprite? standing = city.Owner.FindArmyHexSprite();
                if (standing is not null && standing.Army.Player != player)
                {
                    continue;
                }

                MapCoordinate place = new(city.HexX, city.HexY, city.HexLevel);
                List<MapCoordinate> neighbours = OpenNeighbours(map, center: place);
                if (neighbours.Count < 2)
                {
                    continue;
                }

                town = city;
                start = neighbours[0];
                beyond = neighbours[1];
                garrison = standing ?? PlaceArmyAt(map, player: player, place: place);
                break;
            }
        }

        Assert.NotNull(town);
        Assert.NotNull(garrison);
        MapCoordinate middle = new(town.HexX, town.HexY, town.HexLevel);
        PlayerId owner = garrison.Army.Player!.Value;
        ArmyHexSprite mover = PlaceArmyAt(map, player: owner, place: start);
        int garrisonUnit = garrison.Army.Units[0].UnitId;
        int moverUnit = mover.Army.Units[0].UnitId;
        WaitingMove move = new(1) { Holder = map };
        Cross(map, army: mover, move: move, way: [start, middle, beyond]);
        Run(form, count: 100);
        _ = report.AppendLine($"before save mover {Describe(map, location: mover.Location)} mode {mover.Army.Mode}, garrison {Describe(map, location: garrison.Location)} mode {garrison.Army.Mode}, town {Describe(map, location: middle)}");
        Assert.True(move.IsWaiting);
        Assert.True(mover.Army.Mode.Contains(ArmyModes.Moving));
        Assert.False(garrison.Army.Mode.Contains(ArmyModes.Moving));
        map.FileName = SaveName(ui);
        MessageEventLog yes = new(null, holder: map);
        _ = yes.Yes();
        map.PlayerControl.SaveGameOnExitCallback(yes);
        Assert.True(map.ExitPending);
        Load(ui, name: map.FileName);
        map = ui.Engine.StrategicMap;
        ArmyHexSprite loadedGarrison = SpriteOf(map, unitId: garrisonUnit);
        ArmyHexSprite loadedMover = SpriteOf(map, unitId: moverUnit);
        _ = report.AppendLine($"loaded garrison {loadedGarrison.HexX},{loadedGarrison.HexY} mover {loadedMover.HexX},{loadedMover.HexY} town {middle.X},{middle.Y}");
        Assert.Equal(middle, actual: new MapCoordinate(loadedGarrison.HexX, loadedGarrison.HexY, loadedGarrison.HexLevel));
        Assert.Equal(1, actual: HexGeometry.DeltaHexToRadius(middle.X, middle.Y, loadedMover.HexX, loadedMover.HexY));
        Assert.NotEqual(middle, actual: new MapCoordinate(loadedMover.HexX, loadedMover.HexY, loadedMover.HexLevel));
    });

    // Two armies were moving and one was standing. The hex shows a mover. After the load the army
    // that was standing keeps the hex (issue 688, deviations.md section 320).
    [InstalledCreateFact]
    public Task ALoadedHexWithTwoMovingArmiesKeepsTheOneThatRested() => RunAlone(static (form, report) =>
    {
        UIContext ui = form.UI;
        StrategicMap map = ui.Engine.StrategicMap;
        City? town = null;
        ArmyHexSprite? garrison = null;
        MapCoordinate start = default;
        MapCoordinate beyond = default;
        for (int playerIndex = 1; town is null && playerIndex < map.Players.Count; playerIndex++)
        {
            PlayerId player = PlayerId.FromInt32(playerIndex);
            if (map.Players[player].Status != PlayerStatus.Playing)
            {
                continue;
            }

            foreach (City city in map.Players[player].Structures.OfType<City>())
            {
                if (city.Owner is null || city.HexLevel != 0)
                {
                    continue;
                }

                ArmyHexSprite? standing = city.Owner.FindArmyHexSprite();
                if (standing is not null && standing.Army.Player != player)
                {
                    continue;
                }

                MapCoordinate place = new(city.HexX, city.HexY, city.HexLevel);
                List<MapCoordinate> neighbours = OpenNeighbours(map, center: place);
                if (neighbours.Count < 2)
                {
                    continue;
                }

                town = city;
                start = neighbours[0];
                beyond = neighbours[1];
                garrison = standing ?? PlaceArmyAt(map, player: player, place: place);
                break;
            }
        }

        Assert.NotNull(town);
        Assert.NotNull(garrison);
        MapCoordinate middle = new(town.HexX, town.HexY, town.HexLevel);
        PlayerId owner = garrison.Army.Player!.Value;
        ArmyHexSprite mover = PlaceArmyAt(map, player: owner, place: start);
        int garrisonUnit = garrison.Army.Units[0].UnitId;
        int moverUnit = mover.Army.Units[0].UnitId;
        WaitingMove move = new(1) { Holder = map };
        Cross(map, army: mover, move: move, way: [start, middle, beyond]);
        Run(form, count: 100);
        Assert.True(move.IsWaiting);
        Assert.True(mover.Army.Mode.Contains(ArmyModes.Moving));
        Assert.False(garrison.Army.Mode.Contains(ArmyModes.Moving));
        ArmyHexSprite extra = PlaceArmyAt(map, player: owner, place: start);
        int extraUnit = extra.Army.Units[0].UnitId;
        MapField townField = map.MapContainer.GetField(middle.X, middle.Y, level: middle.MapLevel);
        Assert.True(extra.MoveTo(townField, moveCost: 0));
        extra.Army.Mode |= ArmyModes.Moving;
        List<ArmyHexSprite> stacked = [.. townField.HexSpriteList.OfType<ArmyHexSprite>().Where(sprite => sprite.Owner == townField)];
        ArmyHexSprite shown = townField.FindArmyHexSprite()!;
        int restingCount = stacked.Count(sprite => !sprite.Army.Mode.Contains(ArmyModes.Moving));
        _ = report.AppendLine($"stacked {stacked.Count}, resting {restingCount}, shown moving {shown.Army.Mode.Contains(ArmyModes.Moving)}");
        Assert.Equal(3, actual: stacked.Count);
        Assert.Equal(1, actual: restingCount);
        Assert.True(shown.Army.Mode.Contains(ArmyModes.Moving));
        map.FileName = SaveName(ui);
        MessageEventLog yes = new(null, holder: map);
        _ = yes.Yes();
        map.PlayerControl.SaveGameOnExitCallback(yes);
        Assert.True(map.ExitPending);
        Load(ui, name: map.FileName);
        map = ui.Engine.StrategicMap;
        ArmyHexSprite loadedGarrison = SpriteOf(map, unitId: garrisonUnit);
        ArmyHexSprite loadedMover = SpriteOf(map, unitId: moverUnit);
        ArmyHexSprite loadedExtra = SpriteOf(map, unitId: extraUnit);
        _ = report.AppendLine($"loaded garrison {loadedGarrison.HexX},{loadedGarrison.HexY} mover {loadedMover.HexX},{loadedMover.HexY} extra {loadedExtra.HexX},{loadedExtra.HexY} town {middle.X},{middle.Y}");
        Assert.Equal(middle, actual: new MapCoordinate(loadedGarrison.HexX, loadedGarrison.HexY, loadedGarrison.HexLevel));
        Assert.NotEqual(middle, actual: new MapCoordinate(loadedMover.HexX, loadedMover.HexY, loadedMover.HexLevel));
        Assert.NotEqual(middle, actual: new MapCoordinate(loadedExtra.HexX, loadedExtra.HexY, loadedExtra.HexLevel));
    });
}
