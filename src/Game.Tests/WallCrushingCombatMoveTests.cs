using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Abilities.Passive;
using Aow.Game.Magic.Spells;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.World;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Terrain;

namespace Aow.Game.Tests;

// A city wall stands next to a walking unit with Wall Crushing selected. The selection control
// builds the path to the clicked wall hex, and the route step finds the wall as its target. The
// control armed CombatMoveModes.Climbing instead of WallCrushing, the wall hex failed destination
// validation, the path stayed empty and the click did nothing.
[Collection("Engine")]
[EngineState]
public sealed class WallCrushingCombatMoveTests
{
    private sealed class PlacedUnitHexSprite(CustomNode? owner) : TacticalBattleUnitHexSprite(owner)
    {
        public override sbyte HexX => 2;

        public override sbyte HexY => 2;

        public override sbyte HexLevel => 0;
    }

    private sealed class MapScope : IDisposable
    {
        private readonly IDisposable _previousScope = EngineFixture.UseMap(EngineFixture.Engine.StrategicMapOrNull);

        public MapScope()
        {
            Map = new StrategicMap(null, holder: EngineFixture.Engine);
            EngineFixture.SetMap(Map);
        }

        public StrategicMap Map { get; }

        public void Dispose() => _previousScope.Dispose();
    }

    private static void SetWallHitPoints(CityWall wall)
    {
        MemberNames.Field(typeof(CityWall), name: "WallType")!.SetValue(wall, value: 2);
        wall.SetHitPoints(TacticalTables.WallMaxHitPoints[1]);
    }

    private static GamePack CreateCombatPack()
    {
        GamePack pack = EngineFixture.CreateGamePack(new ImageLibraryManager(null));
        pack.AbilityControl.RegisterAbility(new MovementAbility(null, holder: EngineFixture.Engine, abilityId: AbilityId.Walking) { AbilityName = "Walking", MoveTypes = MoveTypes.Walking });
        pack.AbilityControl.RegisterAbility(new SelfDestructAbility(null, holder: EngineFixture.Engine));
        pack.AbilityControl.RegisterAbility(new WallCrushingAbility(null, holder: EngineFixture.Engine));
        pack.AbilityControl.RegisterAbility(new SpellCastingAbility(null, holder: EngineFixture.Engine));
        pack.AbilityControl.RegisterAbility(new RangedAttackAbility(null, holder: EngineFixture.Engine, abilityId: AbilityId.HurlBoulder)
        {
            RangeRangedAttack = RangedAttackAbility.CombatRange.Long,
            AttackRangedAttack = 3,
            DamageRangedAttack = 7,
            AttackRepeatRangedAttack = 1,
            DamageTypesRangedAttack = DamageTypes.Physical | DamageTypes.Wall,
            BattleView = new()
            {
                BattleEffect = BattleEffectType.Rock,
                RangedPathKind = RangedPathKind.Arc100,
                ShotHitsWalls = true,
                CombatTargetEvaluation = CombatTargetEvaluation.WallPath,
                RangedImpactKind = RangedImpactKind.HurlBoulder,
                StrikeReach = StrikeTargets.AllWalls | StrikeTargets.Structures | StrikeTargets.Terrain,
            },
        });
        pack.SpellControl.RegisterSpell(new FireBall(null, holder: EngineFixture.Engine));
        return pack;
    }

    private static void CrushWallThroughSelectionControl(CityWall wall, AbilityId ability)
    {
        using MapScope scope = new();
        using IDisposable packScope = EngineFixture.UsePack(CreateCombatPack());
        IDisposable previousCombatScope = EngineFixture.UseCombatMap(EngineFixture.Engine.CombatMapOrNull);
        CombatMap map = new(null, holder: EngineFixture.Engine);
        try
        {
            MapContainer container = new(null) { Holder = EngineFixture.Engine };
            MapLevel level = new(container);
            level.CreateMapFieldList(5, 5);
            container.Map = map;
            map.MapContainer = container;
            container.Width = 5;
            container.Height = 5;
            container.LevelCount = 1;
            for (int x = 0; x < 5; x++)
            {
                for (int y = 0; y < 5; y++)
                {
                    MapField field = container.MapLevels[0].Field[x, y];
                    bool border = x == 0 || y == 0 || x == 4 || y == 4;
                    field.SetTerrain(TerrainType.FromOriginal((sbyte)(border ? TerrainType.Border : TerrainType.Grass)));
                    field.OverlayType = null;
                }
            }

            const int wallX = 2;
            const int wallY = 1;
            CityWall.Resource resource = wall is CityWallDoor
                ? new CityWallDoor.Resource(null!) { Holder = EngineFixture.Engine }
                : new CityWall.Resource(null!) { Holder = EngineFixture.Engine };
            wall.SetResource(resource);
            MapField wallField = container.MapLevels[0].Field[wallX, wallY];
            MemberNames.Field(typeof(MultiHexMapObject), name: "StoredHexX")!.SetValue(wall, value: wallX);
            MemberNames.Field(typeof(MultiHexMapObject), name: "StoredHexY")!.SetValue(wall, value: wallY);
            wall.SetOwnerWithoutNotify(wallField);
            _ = wallField.AddHexSprite(wall, hexNumber: 0);
            wallField.UpdateMapField();
            SetWallHitPoints(wall);

            Troop troop = new(null) { Holder = EngineFixture.Engine };
            EngineFixture.GiveAbility(troop, abilityId: AbilityId.Walking);
            EngineFixture.GiveAbility(troop, abilityId: ability);
            TacticalBattle combat = new(null) { Holder = EngineFixture.Engine };
            TacticalBattlePlayer combatPlayer = new(null) { Holder = EngineFixture.Engine, Player = PlayerId.Player1 };
            combatPlayer.SetOwner(combat.CombatData.Players);
            TacticalBattleUnit unit = new(null) { Holder = EngineFixture.Engine, MovePoints = 40, Combat = combat };
            unit.SetUnit(troop);
            unit.SetCombatPlayer(combatPlayerIndex: new CombatPlayerId(0));
            PlacedUnitHexSprite sprite = new(null) { Holder = EngineFixture.Engine };
            sprite.Initialize(unit);
            sprite.SelectedAbility = ability.Value;

            CombatUnitSelectionControl control = map.UnitSelection;
            control.Clear();
            _ = control.AddUnit(sprite);
            control.SetCurrentMove(0);
            control.CalculateMovePath(0, wallX, wallY, mapLevel: 0);

            CombatMoveControlSettings moveControlSettings = Assert.IsType<CombatMoveControlSettings>(control.MoveControlSettings);
            Assert.True(moveControlSettings.MoveFlags.HasFlag(CombatMoveModes.WallCrushing), userMessage: $"Ability {ability} did not arm WallCrushing.");
            MoveSettings settings = control.MoveSettingsList[0];
            Assert.True(settings.Path.Count > 0, userMessage: $"Ability {ability} found no path to the wall hex.");
            Assert.Equal(wallX, settings.Path[0].Location.X);
            Assert.Equal(wallY, settings.Path[0].Location.Y);
            Assert.Equal(0, settings.Path[0].Location.MapLevel);

            control.MoveSelectedRoute();
            MoveSettings routed = control.MoveSettingsList[0];
            Assert.Equal(2, routed.Path.Count);
            Assert.Equal(wallX, routed.Path[0].Location.X);
            Assert.Equal(wallY, routed.Path[0].Location.Y);
            Assert.Equal(0, routed.Path[0].Location.MapLevel);
        }
        finally
        {
            map.SetOwner(null);
            map.Dispose();
            previousCombatScope.Dispose();
        }
    }

    private static void RangedKindKeepsUnitTarget(AbilityId ability, SpellId? spell)
    {
        using MapScope scope = new();
        using IDisposable packScope = EngineFixture.UsePack(CreateCombatPack());
        IDisposable previousCombatScope = EngineFixture.UseCombatMap(EngineFixture.Engine.CombatMapOrNull);
        CombatMap map = new(null, holder: EngineFixture.Engine);
        try
        {
            MapContainer container = new(null) { Holder = EngineFixture.Engine };
            MapLevel level = new(container);
            level.CreateMapFieldList(5, 5);
            container.Map = map;
            map.MapContainer = container;
            container.Width = 5;
            container.Height = 5;
            container.LevelCount = 1;
            for (int x = 0; x < 5; x++)
            {
                for (int y = 0; y < 5; y++)
                {
                    MapField field = container.MapLevels[0].Field[x, y];
                    bool border = x == 0 || y == 0 || x == 4 || y == 4;
                    field.SetTerrain(TerrainType.FromOriginal((sbyte)(border ? TerrainType.Border : TerrainType.Grass)));
                    field.OverlayType = null;
                }
            }

            Troop targetTroop = new(null) { Holder = EngineFixture.Engine };
            TacticalBattleUnit targetUnit = new(null) { Holder = EngineFixture.Engine };
            targetUnit.SetUnit(targetTroop);
            TacticalBattleUnitHexSprite targetSprite = new(null) { Holder = EngineFixture.Engine };
            targetSprite.Initialize(targetUnit);
            MapField targetField = container.MapLevels[0].Field[2, 1];
            targetSprite.SetOwnerWithoutNotify(targetField);
            _ = targetField.AddHexSprite(targetSprite, hexNumber: 0);

            Troop troop = new(null) { Holder = EngineFixture.Engine };
            EngineFixture.GiveAbility(troop, abilityId: AbilityId.Walking);
            EngineFixture.GiveAbility(troop, abilityId: ability);
            TacticalBattle combat = new(null) { Holder = EngineFixture.Engine };
            TacticalBattlePlayer combatPlayer = new(null) { Holder = EngineFixture.Engine, Player = PlayerId.Player1 };
            combatPlayer.SetOwner(combat.CombatData.Players);
            TacticalBattleUnit unit = new(null) { Holder = EngineFixture.Engine, MovePoints = 40, Combat = combat };
            unit.SetUnit(troop);
            unit.SetCombatPlayer(combatPlayerIndex: new CombatPlayerId(0));
            PlacedUnitHexSprite sprite = new(null) { Holder = EngineFixture.Engine };
            sprite.Initialize(unit);
            sprite.SelectedAbility = ability.Value;
            sprite.SelectedSpell = SpellIdExtensions.ToOriginal(spell);

            CombatUnitSelectionControl control = map.UnitSelection;
            control.Clear();
            _ = control.AddUnit(sprite);
            control.SetCurrentMove(0);
            control.CalculateMovePath(0, x: 2, y: 1, mapLevel: 0);
            MoveSettings settings = control.MoveSettingsList[0];
            int pathCount = settings.Path.Count;
            Assert.True(pathCount > 0);

            LocalPlayerCommunicationControl communication = new(EngineFixture.Engine);
            communication.Setup(2);
            _ = scope.Map.PlayerCommunicator.ActivatePlayerCommunicationControl(communication);
            scope.Map.TokenManager.Initialize(scope.Map.PlayerCommunicator);
            scope.Map.TokenManager.CreatePlayer(PlayerId.Player1);
            control.MoveSelectedRoute();

            Assert.Equal(pathCount, control.MoveSettingsList[0].Path.Count);
        }
        finally
        {
            map.SetOwner(null);
            map.Dispose();
            previousCombatScope.Dispose();
        }
    }

    [Fact]
    public void FireballRouteKeepsTheUnitTarget() => RangedKindKeepsUnitTarget(AbilityId.SpellCasting, spell: SpellId.Fireball);

    [Fact]
    public void HurlBoulderRouteKeepsTheUnitTarget() => RangedKindKeepsUnitTarget(AbilityId.HurlBoulder, spell: null);

    [Fact]
    public void WallCrushing117ReachesTheCityWall() => CrushWallThroughSelectionControl(new CityWall(null) { Holder = EngineFixture.Engine }, ability: AbilityId.WallCrushing);

    [Fact]
    public void WallCrushing117ReachesTheCityWallDoor() => CrushWallThroughSelectionControl(new CityWallDoor(null) { Holder = EngineFixture.Engine }, ability: AbilityId.WallCrushing);

    [Fact]
    public void Ability65ReachesTheCityWall() => CrushWallThroughSelectionControl(new CityWall(null) { Holder = EngineFixture.Engine }, ability: AbilityId.SelfDestruct);
}
