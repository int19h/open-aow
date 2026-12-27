using System.Reflection;
using Aow.Engine.Nodes;
using Aow.Game.AI;
using Aow.Game.Combat;
using Aow.Game.Combat.Actions;
using Aow.Game.Draw;
using Aow.Game.Draw.Images;
using Aow.Game.Invariants;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Recording;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;
using Aow.Headless;

namespace Aow.Game.Tests;

// The readable forms of fold 1 change the calls. Each fact below runs one of those calls.
[Collection("Engine")]
[EngineState]
public sealed class ReadabilityReachTests
{
    [Fact]
    public void EnemyWaterMasteryHalvesSurfaceVision()
    {
        using SurfaceMap world = new();
        City city = new(null, holder: EngineFixture.Engine) { Player = PlayerId.Player1 };
        ReflectingPool pool = new(null) { Holder = EngineFixture.Engine, Player = PlayerId.Player1 };
        PlayerStructure structure = new(null) { Holder = EngineFixture.Engine, Player = PlayerId.Player1 };
        Tower tower = new(null) { Holder = EngineFixture.Engine, Player = PlayerId.Player1 };
        SurfaceTroop troop = new() { Holder = EngineFixture.Engine, Player = PlayerId.Player1 };
        Army army = new(null) { Holder = EngineFixture.Engine, Player = PlayerId.Player1, Status = ArmyStatuses.Activated, Location = new MapCoordinate(0, Y: 0, MapLevel: 0) };
        try
        {
            MapField field = world.Level.GetField(0, 0);
            city.SetOwnerWithoutNotify(field);
            pool.SetOwnerWithoutNotify(field);
            structure.SetOwnerWithoutNotify(field);
            tower.SetOwnerWithoutNotify(field);
            troop.SetOwnerWithoutNotify(army);
            Assert.Equal(0, city.HexLevel);
            Assert.Equal(6, city.VisibilityRange());
            Assert.Equal(8, pool.VisibilityRange());
            Assert.Equal(6, structure.VisibilityRange());
            Assert.Equal(12, tower.VisibilityRange());
            Assert.Equal(4, troop.VisibilityRange());

            troop.NewTurnDone(PlayerId.Player1);
            troop.ValidateLifeMastery();
            troop.ValidateDeathMastery();
            _ = troop.CreateMovePointTable();

            world.Map.Players.SetDiplomaticRelation(PlayerId.Player2, otherPlayer: PlayerId.Player1, relation: DiplomaticRelation.War);
            world.Map.Players.GetPlayers(PlayerId.Player2).MagicControl.SetActiveEnchantments(PlayerEnchantmentTypes.WaterMastery);
            Assert.Equal(3, city.VisibilityRange());
            Assert.Equal(4, pool.VisibilityRange());
            Assert.Equal(3, structure.VisibilityRange());
            Assert.Equal(6, tower.VisibilityRange());
            Assert.Equal(2, troop.VisibilityRange());
        }
        finally
        {
            troop.Dispose();
            army.Dispose();
            tower.Dispose();
            structure.Dispose();
            pool.Dispose();
            city.Dispose();
        }
    }

    [Fact]
    public void ABlankRecordingLineIsSkipped()
    {
        const string line = """{"seat":1,"queue":"player","origin":"human","counter":1,"round":0,"addCounter":0,"addRound":0,"addDay":0,"addIndex":0,"addFrames":0,"day":1,"class":"SyncTokenEvent","event":{"TokenCounter":-1}}""";
        using StringReader reader = new(" \t \n" + line + "\n");
        RecordedStream stream = RecordedStream.Parse(reader);
        RecordedInput input = Assert.Single(stream.Inputs);
        Assert.Equal(2, input.LineNumber);
    }

    [Fact]
    public void OverflowBucketsCompareReferences()
    {
        KeyedReferenceSet<int, string> set = new();
        string first = new(c: 'a', count: 1);
        string second = new(c: 'b', count: 1);
        string third = new(c: 'c', count: 1);
        Assert.True(set.Add(1, first));
        Assert.False(set.Add(1, first));
        Assert.True(set.Add(1, second));
        Assert.False(set.Add(1, second));
        Assert.True(set.Add(1, third));
        Assert.True(set.Contains(1, second));
        Assert.True(set.Contains(1, third));
        Assert.False(set.Contains(1, value: new string(c: 'b', count: 1)));
        Assert.True(set.TryMark(1, second));
        Assert.True(set.IsMarked(1, second));
        Assert.False(set.IsMarked(1, third));
    }

    [Fact]
    public void AKilledHeroIsSkippedAtEachCastStep()
    {
        using SurfaceMap world = new();
        world.Map.Status |= HexSpriteMapStatuses.Editting;
        Hero hero = new(null) { Holder = EngineFixture.Engine, Player = PlayerId.Player1, UnitId = 40 };
        Army army = new(null) { Holder = EngineFixture.Engine, Player = PlayerId.Player1 };
        hero.UnitStatus |= UnitStatuses.Killed;
        hero.SetOwnerWithoutNotify(army);
        world.Map.UnitControl.RegisterUnit(hero);
        CastSpellAIPlayerAction action = new(null) { Holder = EngineFixture.Engine };
        try
        {
            List<int> pending = Field<List<int>>(action, name: "_pendingHeroes");
            pending.Add(hero.UnitId);
            SetEnum(action, name: "_step", enumName: "FinishCastingHeroes");
            action.ProcessStates();
            Assert.Empty(pending);

            pending.Add(hero.UnitId);
            SetEnum(action, name: "_step", enumName: "PrefetchIdleHeroes");
            action.ProcessStates();
            Assert.Empty(pending);

            AICastSpellActionList casts = Field<AICastSpellActionList>(action, name: "_castSpellActions");
            AICastSpellAction cast = new(null)
            {
                Holder = EngineFixture.Engine,
                SourceUnitId = hero.UnitId,
                SpellId = SpellId.FromInt32(1),
                Priority = 10,
            };
            cast.SetOwner(casts);
            SetEnum(action, name: "_step", enumName: "CastBestSpell");
            action.ProcessStates();
            Assert.Equal(0, casts.GetCount());
        }
        finally
        {
            action.Dispose();
            hero.Dispose();
            army.Dispose();
        }
    }

    [Fact]
    public void CombatSpellExecutionReadsTheExecutingBit()
    {
        using ImageLibraryManager manager = new(null);
        GamePack pack = EngineFixture.CreateGamePack(manager);
        using IDisposable packScope = EngineFixture.UsePack(pack);
        ReportingSpell spell = new(EngineFixture.Engine);
        Battle battle = new(null) { Holder = EngineFixture.Engine };
        CombatUnit source = new(null) { Holder = EngineFixture.Engine, Combat = battle, Id = 1, Position = 1 };
        CombatUnit target = new(null) { Holder = EngineFixture.Engine, Combat = battle, Id = 2, Position = 2 };
        UnitSpellCombatAction combatAction = new(null) { Holder = EngineFixture.Engine, SourceId = 1, TargetId = 2, Mana = 3 };
        try
        {
            battle.CombatData.AddObject(source);
            battle.CombatData.AddObject(target);
            spell.ExecuteCombatAction(battle, action: combatAction);
            spell.ExecuteCombatCastingDone(battle, action: combatAction);
            Assert.False(battle.Status.Contains(CombatStatuses.Executing));
        }
        finally
        {
            combatAction.Dispose();
            target.Dispose();
            source.Dispose();
            battle.Dispose();
            spell.Dispose();
        }
    }

    [Fact]
    public void AHeroRoundReadsTheDamagedBit()
    {
        using ImageLibraryManager manager = new(null);
        GamePack pack = EngineFixture.CreateGamePack(manager);
        using IDisposable packScope = EngineFixture.UsePack(pack);
        Battle battle = new(null) { Holder = EngineFixture.Engine };
        CombatPlayer player = new(null) { Holder = EngineFixture.Engine, SideIndex = 0 };
        player.SetOwner(battle.CombatData.Players);
        battle.CombatData.Round = 1;
        Ability ability = new(null, holder: EngineFixture.Engine, abilityId: AbilityId.FromInt32(1));
        CombatUnit source = new(null) { Holder = EngineFixture.Engine, Combat = battle };
        CombatObject target = new(null) { Holder = EngineFixture.Engine, Combat = battle };
        RoundHero hero = new() { Holder = EngineFixture.Engine };
        try
        {
            source.SetUnit(hero);
            Assert.True(ability.FastBattleValidRoundDistance(source, target));
        }
        finally
        {
            source.Dispose();
            if (!hero.IsDisposed)
            {
                hero.Dispose();
            }

            target.Dispose();
            ability.Dispose();
            battle.Dispose();
        }
    }

    [Fact]
    public void AutoProduceNamesTheCandidateBeforeTheDraw()
    {
        using SurfaceMap world = new();
        world.Map.Status |= HexSpriteMapStatuses.Editting;
        Player player = world.Map.Players.GetPlayers(PlayerId.Player1);
        world.Map.TokenManager.CreatePlayer(player.PlayerIndex);
        AIPlayerControl control = new(null) { Holder = EngineFixture.Engine, Player = player };
        AutoProduceAIPlayerAction action = new(null) { Holder = EngineFixture.Engine, Control = control };
        ProductionControl production = new(null) { Holder = EngineFixture.Engine };
        Action<string>? previous = EngineFixture.Engine.Hooks.LoadProbe;
        List<string> seen = [];
        EngineFixture.Engine.Hooks.LoadProbe = seen.Add;
        try
        {
            SetEnum(action, name: "_step", enumName: "Produce");
            object list = Field<object>(action, name: "_productions");
            Type productionType = typeof(AutoProduceAIPlayerAction).GetNestedType("AutoProduction", bindingAttr: BindingFlags.NonPublic)
                ?? throw new MissingMemberException(nameof(AutoProduceAIPlayerAction), memberName: "AutoProduction");
            object candidate = Activator.CreateInstance(productionType, production, 0, 10)
                ?? throw new MissingMethodException(productionType.Name, methodName: ".ctor");
            _ = list.GetType().GetMethod("Add")!.Invoke(list, parameters: [candidate]);
            Assert.False(player.GetBusy());
            _ = action.Process();
            Assert.Contains(expectedSubstring: "candidates=0:10:0", actualString: string.Join(separator: "\n", values: seen));
        }
        finally
        {
            EngineFixture.Engine.Hooks.LoadProbe = previous;
            production.Dispose();
            action.Dispose();
            control.Dispose();
        }
    }

    [Fact]
    public void ATransferLeaderCountsMatchingItems()
    {
        using SurfaceMap world = new();
        GameEngine engine = EngineFixture.Engine;
        WorldMapCampaign? previous = engine.Campaign;
        WorldMapCampaign campaign = new(null) { Holder = engine };
        SetCampaign(engine, campaign);
        Leader leader = new(null) { Holder = engine, UnitId = 42 };
        Item match = new(null) { Holder = engine, ItemId = 42 };
        Item other = new(null) { Holder = engine, ItemId = 7 };
        try
        {
            campaign.TransferSettings.SetLeader(leader);
            match.SetOwner(campaign.TransferSettings.Items);
            other.SetOwner(campaign.TransferSettings.Items);
            CampaignVictory victory = new(engine, seatType: PlayerType.Cpu1);
            PropertyInfo day = typeof(CampaignVictory).GetProperty(nameof(CampaignVictory.Day))
                ?? throw new MissingMemberException(nameof(CampaignVictory), memberName: nameof(CampaignVictory.Day));
            day.SetValue(victory, value: 1);
            victory.Finish();
            object finished = victory.Finished ?? throw new InvalidOperationException("Finish left no record.");
            object leaderRecord = finished.GetType().GetProperty("leader")!.GetValue(finished)
                ?? throw new InvalidOperationException("Finish left no leader.");
            int[] items = (int[])leaderRecord.GetType().GetProperty("items")!.GetValue(leaderRecord)!;
            Assert.Equal([42], items);
        }
        finally
        {
            other.Dispose();
            match.Dispose();
            leader.Dispose();
            campaign.Dispose();
            SetCampaign(engine, campaign: previous);
            _ = world;
        }
    }

    [Fact]
    public void SpellSweepSearchesUseExists()
    {
        using SurfaceMap world = new();
        CombatMap combat = new(null, holder: EngineFixture.Engine);
        BattleEffectSprite effect = new(null) { Holder = EngineFixture.Engine, EffectType = BattleEffectType.SacredWrath, Done = false };
        combat.Effects.Add(effect);
        City city = new(null, holder: EngineFixture.Engine);
        try
        {
            Assert.True((bool)Call("NeedsShownCompletion", combat)!);
            effect.Done = true;
            Assert.False((bool)Call("NeedsShownCompletion", combat)!);
            Assert.True((bool)Call("Listed", new List<City> { city }, city)!);
            Assert.False((bool)Call("Listed", new List<City>(), city)!);
            Hero hero = new(null) { Holder = EngineFixture.Engine, Player = PlayerId.Player1 };
            try
            {
                _ = Call("EnsureAnarchyCity", world.Map, world.Map.Players.GetPlayers(PlayerId.Player1), hero);
                _ = Call("EnsureRazedCity", world.Map, hero);
            }
            finally
            {
                hero.Dispose();
            }
        }
        finally
        {
            city.Dispose();
            effect.Dispose();
            combat.Dispose();
        }
    }

    private static object? Call(string name, params object?[] arguments)
    {
        MethodInfo method = typeof(SpellSweep).GetMethod(name, bindingAttr: BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new MissingMethodException(nameof(SpellSweep), methodName: name);
        return method.Invoke(obj: null, parameters: arguments);
    }

    private static void SetCampaign(GameEngine engine, WorldMapCampaign? campaign)
    {
        PropertyInfo property = typeof(GameEngine).GetProperty(nameof(GameEngine.Campaign))
            ?? throw new MissingMemberException(nameof(GameEngine), memberName: nameof(GameEngine.Campaign));
        property.SetValue(engine, value: campaign);
    }

    private static T Field<T>(object target, string name)
    {
        FieldInfo field = target.GetType().GetField(name, bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingFieldException(target.GetType().Name, fieldName: name);
        return (T)field.GetValue(target)!;
    }

    private static void SetEnum(object target, string name, string enumName)
    {
        FieldInfo field = target.GetType().GetField(name, bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingFieldException(target.GetType().Name, fieldName: name);
        object value = Enum.Parse(field.FieldType, value: enumName);
        field.SetValue(target, value: value);
    }

    // Sailing is enabled and the move type stays walking, so the mastery reads run and the shared table stays put.
    private sealed class SurfaceTroop : Troop
    {
        public SurfaceTroop() : base(null)
        {
        }

        public override bool GetAbilityEnabled(AbilityId abilityId) => abilityId == AbilityId.Sailing;

        public override int GetAbilityLevel(AbilityId abilityId) => 0;

        public override MoveTypes GetMoveTypes() => MoveTypes.Walking;
    }

    // Moves stays below 32, so the damaged-bit read is the one that decides the round.
    private sealed class RoundHero : Hero
    {
        public RoundHero() : base(null)
        {
        }

        public override int Moves => 1;
    }

    private sealed class ReportingSpell(EngineObject holder) : UnitSpell(null, holder: holder, spellId: SpellId.FromInt32(1))
    {
        public override bool ExecuteSpell(Troop source, Troop target, int mana, Span<int> data) => true;
    }

    private sealed class SurfaceMap : IDisposable
    {
        private readonly IDisposable _scope;

        public SurfaceMap()
        {
            Map = new StrategicMap(null, holder: EngineFixture.Engine);
            _scope = EngineFixture.UseMap(Map);
            Map.Players.SetNumberOfPlayers(2);
            Container = new MapContainer(null) { Holder = EngineFixture.Engine, Map = Map };
            Map.MapContainer = Container;
            Level = new MapLevel(Container) { Holder = EngineFixture.Engine, HexLevel = 0 };
            Level.CreateMapFieldList(2, height: 2);
            Container.Width = 2;
            Container.Height = 2;
            Container.LevelCount = 1;
        }

        public StrategicMap Map { get; }

        public MapContainer Container { get; }

        public MapLevel Level { get; }

        public void Dispose()
        {
            Map.Dispose();
            _scope.Dispose();
        }
    }
}
