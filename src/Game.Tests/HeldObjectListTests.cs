using System.Reflection;
using Aow.Engine;
using Aow.Game.AI;
using Aow.Game.AI.Groups;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Net;
using Aow.Game.Session;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;

namespace Aow.Game.Tests;

/// <summary>
/// The rule lists that hold live objects over a longer time, with an object that ends while the list holds it
/// (issue 331). The original kept ids and found nothing for the ended object.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class HeldObjectListTests
{
    // The structure control reads the class of a structure.
    static HeldObjectListTests() => _ = EngineClass.Register(classId: 900_331, create: static _ => new QueuedStructure("", turns: []));

    [Fact]
    public void AHuntTargetThatLeavesTheMapIsNotHuntedAnyMore()
    {
        using UnitMapScope scope = new();
        Unit first = scope.Register(NewUnit(unitId: 11, player: PlayerId.Player1));
        Unit second = scope.Register(NewUnit(unitId: 12, player: PlayerId.Player2));
        using HuntAIGroup group = Hunting(first, second);

        scope.Map.UnitControl.UnregisterUnit(second);

        Assert.True(group.HuntingPlayer(PlayerId.Player1));
        Assert.False(group.HuntingPlayer(PlayerId.Player2));
        // The save keeps the entry and the order until the group forgets the target.
        Assert.Equal([11, 12], TargetIds(group));
    }

    // Play does not give an id again since issue 674. Under the emulation switch the id of the last unit goes to the
    // next new unit. The group does not hunt that unit, which it never met.
    [Fact]
    public void AUnitWithTheIdOfAnEndedTargetIsNotHunted()
    {
        using UnitMapScope scope = new();
        Unit hunted = scope.Register(NewUnit(unitId: 11, player: PlayerId.Player1));
        using HuntAIGroup group = Hunting(hunted);
        scope.Map.UnitControl.UnregisterUnit(hunted);

        _ = scope.Register(NewUnit(unitId: 11, player: PlayerId.Player2));

        Assert.False(group.HuntingPlayer(PlayerId.Player2));
    }

    [Fact]
    public void HuntTargetsAreStoredInOrderWithTheIdOfAnEndedUnit()
    {
        using UnitMapScope scope = new();
        Unit live = scope.Register(NewUnit(unitId: 12, player: PlayerId.Player2));
        Unit ended = scope.Register(NewUnit(unitId: 30, player: PlayerId.Player2));
        using HuntAIGroup group = Hunting(live, ended, live);
        scope.Map.UnitControl.UnregisterUnit(ended);
        byte[] image = Image(group);

        using HuntAIGroup loaded = new(null) { Holder = EngineFixture.Engine };
        EngineFixture.Engine.ReadObjectImage(image, engineObject: loaded, progress: null, classTable: "game");
        Assert.Equal([12, 30, 12], TargetIds(loaded));
        Assert.Equal(image, Image(loaded));

        Resolve(loaded, scope.Map.UnitControl);
        Assert.True(loaded.HuntingPlayer(PlayerId.Player2));
        Assert.Equal([12, 30, 12], TargetIds(loaded));
        Assert.Equal(image, Image(loaded));
    }

    [Theory]
    [InlineData("FinishCastingHeroes")]
    [InlineData("PrefetchIdleHeroes")]
    public void AHeroThatLeavesTheMapIsSkippedInItsCastTurn(string stepName)
    {
        using UnitMapScope scope = new();
        scope.Map.Status |= HexSpriteMapStatuses.Editting;
        Hero hero = new(null) { Holder = EngineFixture.Engine, Player = PlayerId.Player1, UnitId = 40 };
        Army army = new(null) { Holder = EngineFixture.Engine, Player = PlayerId.Player1 };
        hero.SetOwnerWithoutNotify(army);
        scope.Map.UnitControl.RegisterUnit(hero);
        // No player control stands behind the action, so a turn of the hero ends in an exception.
        CastSpellAIPlayerAction action = new(null) { Holder = EngineFixture.Engine };
        try
        {
            int pendingCount = Queue(action, listName: "_pendingHeroes", hero: hero, stepName: stepName);
            Assert.Equal(1, pendingCount);
            scope.Map.UnitControl.UnregisterUnit(hero);

            action.ProcessStates();

            Assert.Equal(0, QueueCount(action, listName: "_pendingHeroes"));
            Assert.Equal(0, QueueCount(action, listName: "_idleHeroes"));
        }
        finally
        {
            action.Dispose();
            hero.Dispose();
            army.Dispose();
        }
    }

    [Fact]
    public void ACastOfAHeroThatLeftTheMapIsDropped()
    {
        using UnitMapScope scope = new();
        scope.Map.Status |= HexSpriteMapStatuses.Editting;
        Hero hero = new(null) { Holder = EngineFixture.Engine, Player = PlayerId.Player1, UnitId = 40 };
        scope.Map.UnitControl.RegisterUnit(hero);
        CastSpellAIPlayerAction action = new(null) { Holder = EngineFixture.Engine };
        try
        {
            AICastSpellActionList casts = (AICastSpellActionList)PrivateField(action, name: "_castSpellActions").GetValue(action)!;
            Cast(hero, spellId: SpellId.FromInt32(1)).SetOwner(casts);
            scope.Map.UnitControl.UnregisterUnit(hero);
            SetStep(action, stepName: "CastBestSpell");

            action.ProcessStates();

            Assert.Equal(0, casts.Count);
            Assert.Equal(0, QueueCount(action, listName: "_castingHeroes"));
        }
        finally
        {
            action.Dispose();
            hero.Dispose();
        }
    }

    [Fact]
    public void AStructureThatEndsInTheQueueIsSkippedAndTheOrderStays()
    {
        using UnitMapScope scope = new();
        LocalPlayerCommunicationControl communication = new(EngineFixture.Engine);
        communication.Setup(scope.Map.Players.Count);
        for (int i = 0; i < scope.Map.Players.Count; i++)
        {
            communication.SetConnectionMode(mode: ConnectionMode.Global, index: PlayerId.FromInt32(i));
        }

        _ = scope.Map.PlayerCommunicator.ActivatePlayerCommunicationControl(communication);
        scope.Map.TokenManager.Initialize(scope.Map.PlayerCommunicator);
        scope.Map.SetupPlayerControl(PlayMode.Turn, connection: PlayerConnectionType.Local);
        scope.Map.CurrentPlayer = PlayerId.Player1;
        List<string> turns = [];
        StructureControl structures = scope.Map.StructureControl;
        QueuedStructure[] queued = [.. new[] { "first", "second", "third", "fourth" }.Select(name => new QueuedStructure(name, turns: turns) { Holder = EngineFixture.Engine })];
        foreach (QueuedStructure structure in queued)
        {
            structures.Register(structure);
        }

        StructureAIPlayerAction action = new(null) { Holder = EngineFixture.Engine, Control = scope.Map.Players[PlayerId.Player1].AIControl };
        try
        {
            Assert.False(scope.Map.Players[PlayerId.Player1].IsBusy);
            Assert.True(action.Activate());
            // The turn of the third structure razes the second.
            queued[2].TurnTaken = () => structures.Unregister(queued[1]);

            Assert.False(action.Process());

            Assert.Equal(["fourth", "third", "first"], turns);
        }
        finally
        {
            action.Dispose();
            foreach (QueuedStructure structure in queued)
            {
                if (structures.IndexOfId(structure.StructureId) != -1)
                {
                    structures.Unregister(structure);
                }

                structure.Dispose();
            }
        }
    }

    private static Unit NewUnit(int unitId, PlayerId player) => new(null) { Holder = EngineFixture.Engine, UnitId = unitId, Player = player };

    private static byte[] Image(HuntAIGroup group) => EngineFixture.Engine.WriteObjectImage(group, progress: null, classTable: "game");

    private static HuntAIGroup Hunting(params Troop[] targets)
    {
        HuntAIGroup group = new(null) { Holder = EngineFixture.Engine };
        group.Targets.AddRange(targets.Select(static troop => new HuntTarget(troop)));
        return group;
    }

    private static int[] TargetIds(HuntAIGroup group) => [.. group.Targets.Select(static target => target.UnitId)];

    private static void Resolve(HuntAIGroup group, UnitControl unitControl)
    {
        HuntTarget[] resolved = [.. group.Targets.Select(target => target.Resolve(unitControl))];
        group.Targets.Clear();
        group.Targets.AddRange(resolved);
    }

    private static AICastSpellAction Cast(Hero hero, SpellId spellId)
        => new(null) { Holder = EngineFixture.Engine, Source = hero, SpellId = spellId, Priority = 10 };

    private static int Queue(CastSpellAIPlayerAction action, string listName, Hero hero, string stepName)
    {
        List<Hero> heroes = (List<Hero>)PrivateField(action, name: listName).GetValue(action)!;
        heroes.Add(hero);
        SetStep(action, stepName: stepName);
        return heroes.Count;
    }

    private static int QueueCount(CastSpellAIPlayerAction action, string listName)
        => ((System.Collections.ICollection)PrivateField(action, name: listName).GetValue(action)!).Count;

    private static void SetStep(CastSpellAIPlayerAction action, string stepName)
    {
        FieldInfo field = PrivateField(action, name: "_step");
        field.SetValue(action, value: Enum.Parse(field.FieldType, value: stepName));
    }

    private static FieldInfo PrivateField(object target, string name)
        => target.GetType().GetField(name, bindingAttr: BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingFieldException(target.GetType().Name, fieldName: name);

    private sealed class QueuedStructure(string name, List<string> turns) : Structure(null)
    {
        public Action? TurnTaken { get; set; }

        public override bool ExecuteAI(PlayerId? player, AIPlayerProcessPhase phase)
        {
            turns.Add(name);
            TurnTaken?.Invoke();
            return false;
        }
    }
}
