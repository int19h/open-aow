using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Magic.Abilities;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;

namespace Aow.Game.Tests;

// A city attack stores the combat wall in the tactical object list. The tactical AI passes that wall
// into the terrain path, and the hero item search reads every object as a tactical unit. The original
// cast does not check. The path compares the reference, and the search skips a non-matching object.
[Collection("Engine")]
[EngineState]
public sealed class TacticalBattleWallCastTests
{
    private sealed class PlacedUnitHexSprite(CustomNode? owner) : TacticalBattleUnitHexSprite(owner)
    {
        public override sbyte HexX => 4;

        public override sbyte HexY => 9;
    }

    [Fact]
    public void TerrainPathAcceptsTheCombatWallAsIgnore()
    {
        BattleAI ai = new(EngineFixture.Engine);
        CombatMoveControlSettings settings = new(null) { Holder = EngineFixture.Engine };
        MovePath path = [];
        TacticalBattle combat = new(null) { Holder = EngineFixture.Engine };
        OwningNode objects = combat.CombatData.CombatObjects;
        TacticalBattleUnit unit = new(objects) { Combat = combat };
        CombatWall wall = new(objects) { Combat = combat };
        wall.Setup(1, wallType: 1, combatPlayerIndex: new CombatPlayerId(0));
        Assert.Equal((-1, 0), ai.MakeTerrainPath(settings, path, unit, ignore: wall, freeStrikes: true, findWalls: true, cost: 1));
        Assert.Equal((-1, 0), ai.MakeTerrainPath(settings, path, unit, ignore: unit, freeStrikes: true, findWalls: false, cost: 1));
        Assert.Equal((-1, 0), ai.MakeTerrainPath(settings, path, unit, ignore: null, freeStrikes: false, findWalls: false, cost: 1));
    }

    [Fact]
    public void UnitLocationSkipsTheCombatWallAndFindsTheUnit()
    {
        IDisposable previousScope = EngineFixture.UseCombatMap(EngineFixture.Engine.CombatMapOrNull);
        CombatMap map = new(null, holder: EngineFixture.Engine);
        try
        {
            TacticalBattle combat = new(null) { Holder = EngineFixture.Engine };
            map.SetCombat(combat);
            OwningNode objects = combat.CombatData.CombatObjects;
            Troop hero = new(null) { Holder = EngineFixture.Engine };
            CombatWall wall = new(objects) { Combat = combat };
            wall.Setup(1, wallType: 1, combatPlayerIndex: new CombatPlayerId(0));
            TacticalBattleUnit unit = new(objects) { Combat = combat, Id = 2, Position = 1 };
            unit.SetUnit(hero);
            unit.UnitHexSprite = new PlacedUnitHexSprite(null) { Holder = EngineFixture.Engine, Unit = unit };
            Assert.Equal(new MapCoordinate(4, 9, 0), actual: map.GetUnitLocation(hero));
            Assert.Null(map.GetUnitLocation(new Troop(null) { Holder = EngineFixture.Engine }));
        }
        finally
        {
            map.SetOwner(null);
            map.Dispose();
            previousScope.Dispose();
        }
    }
}
