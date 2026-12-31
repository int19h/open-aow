using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.World.Map;
using Aow.Game.World.Terrain;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 515: a unit with Wall Crushing chooses a wall or a gate with an enemy on it (deviations.md section 336).
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class HeldWall515Tests(ITestOutputHelper output)
{
    private const int FrameLimit = 4_000;
    private const int SeedCount = 12;

    // The player chooses the ability, clicks the hex and clicks it again. The first click shows the path.
    [InstalledManifestTheory(playedSave: true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void AClickOnAHeldWallIsAClickOnAnEmptyOne(bool emulatesOriginalBugs, bool isGate)
    {
        BattleRules683Tests.InBattle(attackers: ["Titan"], defenders: ["Elephant"], body: map =>
        {
            using EmulatedOriginalBugs emulation = new(emulatesOriginalBugs);
            TacticalBattleUnit crusher = BattleRules683Tests.Find(map, name: "Titan");
            TacticalBattleUnit defender = BattleRules683Tests.Find(map, name: "Elephant");
            MapField home = defender.UnitHexSprite.Owner;
            (CityWall wall, MapField start) = WallAndStart(map, isGate: isGate);
            Choice empty = Click(map, crusher, wall, start);
            BattleRules683Tests.PlaceAt(defender, field: wall.Owner);
            Choice held = Click(map, crusher, wall, start);
            BattleRules683Tests.PlaceAt(defender, field: home);
            output.WriteLine($"gate {isGate}, empty {empty}");
            output.WriteLine($"gate {isGate}, held  {held}");
            Assert.True(empty is { StepCount: > 2, WallDamage: > 0, HitPointsLost: 0 });
            Assert.Equal(emulatesOriginalBugs ? new Choice(RefusedCursor, StepCount: 0, Cost: 0, WallDamage: 0, HitPointsLost: 0) : empty, actual: held);
            Assert.Equal(defender.Hits, actual: defender.HitPoints);
        });
    }

    // The battle AI looks for the path with the same flag before it starts the ability. Only the chosen hex is allowed:
    // no path leads through a held one.
    [InstalledManifestTheory(playedSave: true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void OnlyAnEnemyOnTheWallMakesNoDifference(bool emulatesOriginalBugs, bool isGate)
    {
        BattleRules683Tests.InBattle(attackers: ["Titan", "Red Dragon"], defenders: ["Elephant", "Undead Bone Horror"], body: map =>
        {
            TacticalBattleUnit crusher = BattleRules683Tests.Find(map, name: "Titan");
            TacticalBattleUnit friend = BattleRules683Tests.Find(map, name: "Red Dragon");
            TacticalBattleUnit defender = BattleRules683Tests.Find(map, name: "Elephant");
            MapField home = defender.UnitHexSprite.Owner;
            MapField friendHome = friend.UnitHexSprite.Owner;
            (CityWall wall, MapField start) = WallAndStart(map, isGate: isGate);
            BattleRules683Tests.PlaceAt(crusher, field: start);
            using EmulatedOriginalBugs emulation = new(emulatesOriginalBugs);
            (int empty, int emptySelfDestruct, int emptyMelee) = Lengths();
            BattleRules683Tests.PlaceAt(defender, field: wall.Owner);
            (int held, int heldSelfDestruct, int heldMelee) = Lengths();
            BattleRules683Tests.PlaceAt(defender, field: home);
            BattleRules683Tests.PlaceAt(friend, field: wall.Owner);
            (int own, int ownSelfDestruct, int ownMelee) = Lengths();
            BattleRules683Tests.PlaceAt(friend, field: friendHome);

            // Rubble under an enemy is no wall.
            int hitPoints = wall.HitPoints;
            BattleRules683Tests.PlaceAt(defender, field: wall.Owner);
            wall.SetHitPoints(0);
            int rubble = Length(map, unit: crusher, target: wall.Owner, ability: AbilityId.WallCrushing, flags: CombatMoveModes.WallCrushing);
            wall.SetHitPoints(hitPoints);
            BattleRules683Tests.PlaceAt(defender, field: home);

            output.WriteLine($"gate {isGate}: crush {empty} {held} {own} rubble {rubble}, self destruct {emptySelfDestruct} {heldSelfDestruct} {ownSelfDestruct}, melee {emptyMelee} {heldMelee} {ownMelee}");
            Assert.True(empty > 2);
            Assert.Equal(emulatesOriginalBugs ? 0 : empty, actual: held);
            Assert.Equal(0, actual: own);
            Assert.Equal(0, actual: rubble);
            Assert.Equal((empty, 0), actual: (heldSelfDestruct, ownSelfDestruct));
            Assert.Equal((empty, 0), actual: (heldMelee, ownMelee));

            (int Crush, int SelfDestruct, int Melee) Lengths() => (
                Length(map, unit: crusher, target: wall.Owner, ability: AbilityId.WallCrushing, flags: CombatMoveModes.WallCrushing),
                Length(map, unit: crusher, target: wall.Owner, ability: AbilityId.SelfDestruct, flags: CombatMoveModes.WallCrushing),
                Length(map, unit: crusher, target: wall.Owner, ability: null, flags: CombatMoveModes.None));
        });
    }

    // A flying unit crosses an empty wall and goes around a held one.
    [InstalledManifestFact(playedSave: true)]
    public void NoWayLeadsThroughAHeldWall()
    {
        BattleRules683Tests.InBattle(attackers: ["Titan"], defenders: ["Elephant"], body: map =>
        {
            TacticalBattleUnit crusher = BattleRules683Tests.Find(map, name: "Titan");
            TacticalBattleUnit defender = BattleRules683Tests.Find(map, name: "Elephant");
            (CityWall wall, MapField start) = WallAndStart(map, isGate: false);
            BattleRules683Tests.PlaceAt(crusher, field: start);
            crusher.SetAbilityEnabled(AbilityId.Flying, enabled: true);
            MapField[] targets = [.. Enumerable.Range(HexGeometry.NeighborCount + 1, count: 12)
                .Select(hexNumber => BattleRules683Tests.Neighbour(map, field: wall.Owner, direction: hexNumber))
                .Where(field => field != start && field.FindChild(TacticalBattleUnitHexSprite.ClassId) is null)];
            int emptyCount = CountThrough();
            BattleRules683Tests.PlaceAt(defender, field: wall.Owner);
            output.WriteLine($"{emptyCount} ways through the empty wall hex");
            Assert.True(emptyCount > 0);
            Assert.Equal(0, actual: CountThrough());

            int CountThrough() => targets.Count(target => Way(map, unit: crusher, target: target, ability: AbilityId.WallCrushing, flags: CombatMoveModes.WallCrushing).Contains((wall.HexX, wall.HexY)));
        });
    }

    // Turns of the battle AI, with an attacker that has Wall Crushing alone or a melee attack too.
    [InstalledManifestTheory(playedSave: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void TheBattleAICrushesAHeldWall(bool emulatesOriginalBugs)
    {
        BattleRules683Tests.InBattle(attackers: ["Titan"], defenders: ["Elephant"], body: map =>
        {
            using EmulatedOriginalBugs emulation = new(emulatesOriginalBugs);
            TacticalBattleUnit crusher = BattleRules683Tests.Find(map, name: "Titan");
            TacticalBattleUnit defender = BattleRules683Tests.Find(map, name: "Elephant");
            BattleRules683Tests.EndTurnUntil(map, player: crusher.CombatPlayer);
            MapField home = defender.UnitHexSprite.Owner;
            (CityWall wall, MapField start) = WallAndStart(map, isGate: false);
            foreach (bool isMelee in (bool[])[false, true])
            {
                foreach (bool isHeld in (bool[])[false, true])
                {
                    int damage = 0;
                    int defenderDamage = 0;
                    int otherDamage = 0;
                    for (int seed = 1; seed <= SeedCount; seed++)
                    {
                        foreach (CityWall each in map.Walls)
                        {
                            each.SetHitPoints(TacticalTables.WallMaxHitPoints[each.WallType - 1]);
                        }

                        defender.SetHitPoints(defender.Hits);
                        crusher.SetHitPoints(crusher.Hits);
                        crusher.SetAbilityEnabled(AbilityId.WallCrushing, enabled: true);
                        crusher.SetAbilityEnabled(AbilityId.Strike, enabled: isMelee);
                        crusher.MovePoints = 40;
                        BattleRules683Tests.PlaceAt(crusher, field: start);
                        BattleRules683Tests.PlaceAt(defender, field: isHeld ? wall.Owner : home);

                        int total = map.Walls.Sum(static each => each.HitPoints);
                        map.Engine.StrategicMap.DefendersSeed = seed;
                        map.AI.Reset();
                        map.AI.BeginTurn();
                        for (int i = 0; i < FrameLimit && map.AI.Status != BattleAI.AIStatus.Done; i++)
                        {
                            Frame(map);
                            map.AI.ContinueTurn();
                        }

                        damage += TacticalTables.WallMaxHitPoints[wall.WallType - 1] - wall.HitPoints;
                        otherDamage += total - map.Walls.Sum(static each => each.HitPoints);
                        defenderDamage += defender.Hits - defender.HitPoints;
                    }

                    output.WriteLine($"AI emulates {emulatesOriginalBugs} melee {isMelee} held {isHeld}: this wall {damage}, all walls {otherDamage}, defender {defenderDamage}");
                    bool isRefused = isHeld && (isMelee || emulatesOriginalBugs);
                    Assert.Equal(isRefused, actual: damage == 0);
                    Assert.Equal(damage, actual: otherDamage);
                    // A unit with a melee attack attacks the enemy on the wall, as before.
                    Assert.Equal(isHeld && isMelee, actual: defenderDamage != 0);
                }
            }
        });
    }

    private const int RefusedCursor = 89;

    /// <summary>What two clicks on a hex show and do.</summary>
    private readonly record struct Choice(int Cursor, int StepCount, int Cost, int WallDamage, int HitPointsLost);

    private static Choice Click(CombatMap map, TacticalBattleUnit crusher, CityWall wall, MapField start)
    {
        CombatPlayerId player = crusher.CombatPlayer!.Value;
        BattleRules683Tests.EndTurnUntil(map, player: player);
        map.SetSeatedCombatPlayer(player);
        BattleRules683Tests.PlaceAt(crusher, field: start);
        crusher.SetAbilityEnabled(AbilityId.WallCrushing, enabled: true);
        crusher.SetHitPoints(crusher.Hits);
        crusher.MovePoints = 40;
        int maximum = TacticalTables.WallMaxHitPoints[wall.WallType - 1];
        wall.SetHitPoints(maximum);
        map.Engine.StrategicMap.DefendersSeed = 5;
        CombatUnitSelectionControl selection = map.UnitSelection;
        selection.Clear();
        _ = selection.AddUnit(crusher.UnitHexSprite);
        selection.SetCurrentMove(0);
        crusher.UnitHexSprite.SelectedAbility = AbilityId.WallCrushing.Value;
        MemberNames.Field(typeof(GameMap), name: "ViewPixelX")!.SetValue(map, value: 0);
        MemberNames.Field(typeof(GameMap), name: "ViewPixelY")!.SetValue(map, value: 0);
        (int pixelX, int pixelY) = HexGeometry.HexToPixel(wall.HexX, wall.HexY);
        map.Mouse.SetCapture(selection);
        map.Mouse.Down(MouseButton.Left, shift: ShiftStates.None, viewX: pixelX + 24, viewY: pixelY + 16);
        Assert.Equal((wall.HexX, wall.HexY), actual: map.Mouse.Hex);
        MemberNames.Field(typeof(CombatUnitSelectionControl), name: "_cursorImage")!.SetValue(selection, value: 0);
        selection.UpdateMoveCursor();
        int cursor = map.Mouse.Cursor;
        selection.MoveSettingsList[0].Path.Clear();
        selection.MouseDownEvent(map.Mouse, e: EventArgs.Empty);
        int stepCount = selection.MoveSettingsList[0].Path.Count;
        int cost = stepCount == 0 ? 0 : selection.MoveSettingsList[0].PathMovePoints;
        selection.MouseDownEvent(map.Mouse, e: EventArgs.Empty);
        for (int i = 0; i < FrameLimit && !map.Engine.StrategicMap.TokenManager.PlayerReady(map.CurrentPlayer); i++)
        {
            Frame(map);
        }

        Assert.True(map.Engine.StrategicMap.TokenManager.PlayerReady(map.CurrentPlayer));
        selection.Clear();
        crusher.UnitHexSprite.SelectedAbility = -1;
        return new Choice(cursor, stepCount, cost, WallDamage: maximum - wall.HitPoints, HitPointsLost: crusher.Hits - crusher.HitPoints);
    }

    private static void Frame(CombatMap map)
    {
        map.Engine.StrategicMap.TokenManager.Process();
        map.NewFrame();
    }

    private static int Length(CombatMap map, TacticalBattleUnit unit, MapField target, AbilityId? ability, CombatMoveModes flags)
        => Way(map, unit: unit, target: target, ability: ability, flags: flags).Count;

    // The hexes of the way, from the target back to the unit.
    private static List<(int X, int Y)> Way(CombatMap map, TacticalBattleUnit unit, MapField target, AbilityId? ability, CombatMoveModes flags)
    {
        using CombatMoveControlSettings settings = new(null) { Holder = map.Engine };
        settings.SetSourcePosition(unit.UnitHexSprite.HexX, unit.UnitHexSprite.HexY, 0);
        settings.SetDestinationPosition(target.HexX, target.HexY, 0);
        settings.ArmyHexSprite = unit.UnitHexSprite;
        settings.MoveFlags = CombatMoveModes.Melee | flags;
        settings.MovePointTable = unit.Troop.CreateMovePointTable();
        settings.Player = unit.Player;
        unit.UnitHexSprite.SelectedAbility = ability?.Value ?? -1;
        map.MoveControl.ProcessMove(settings);
        unit.UnitHexSprite.SelectedAbility = -1;
        return [.. settings.Path.Select(static step => (step.Location.X, step.Location.Y))];
    }

    // A standing wall or gate, and a free hex two steps outside of it.
    private static (CityWall Wall, MapField Start) WallAndStart(CombatMap map, bool isGate)
    {
        TacticalBattleUnit walker = BattleRules683Tests.Find(map, name: "Titan");
        MapField home = walker.UnitHexSprite.Owner;
        foreach (CityWall wall in map.Walls.Where(wall => wall.HitPoints > 0 && (wall is CityWallDoor) == isGate))
        {
            for (int hexNumber = HexGeometry.NeighborCount + 1; hexNumber <= 18; hexNumber++)
            {
                MapField field = BattleRules683Tests.Neighbour(map, field: wall.Owner, direction: hexNumber);
                if (field.FindChild(TacticalBattleUnitHexSprite.ClassId) is null && field.FindChild(CityWall.ClassId) is null && field.FindChild(CityWallDoor.ClassId) is null)
                {
                    BattleRules683Tests.PlaceAt(walker, field: field);
                    int length = Length(map, unit: walker, target: wall.Owner, ability: AbilityId.WallCrushing, flags: CombatMoveModes.WallCrushing);
                    int homeLength = Length(map, unit: walker, target: home, ability: null, flags: CombatMoveModes.Move);
                    BattleRules683Tests.PlaceAt(walker, field: home);
                    if (length == 3 && homeLength > 0)
                    {
                        return (wall, field);
                    }
                }
            }
        }

        throw new InvalidOperationException("No wall has a free hex two steps outside.");
    }
}
