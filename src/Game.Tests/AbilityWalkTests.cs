using Aow.Game.Combat;
using Aow.Game.Magic.Abilities;
using Aow.Game.Session;
using Aow.Game.Units;

namespace Aow.Game.Tests;

/// <summary>
/// A walk over the abilities of an owner calls what was there at its start and is still there.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class AbilityWalkTests : IDisposable
{
    private readonly List<Ability> _created = [];
    private readonly List<(int Slot, Ability? Previous)> _replaced = [];

    public void Dispose()
    {
        foreach ((int slot, Ability? previous) in Enumerable.Reverse(_replaced))
        {
            EngineFixture.Engine.GamePack.AbilityControl.Abilities[slot] = previous;
        }

        foreach (Ability ability in _created)
        {
            ability.Dispose();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnAbilityThatLeftDuringTheWalkDoesNotAct(bool startsDay)
    {
        List<AbilityId> calls = [];
        AbilityOwner owner = NewOwner();
        Give(owner, abilityId: AbilityId.Walking, calls: calls);
        Give(owner, abilityId: AbilityId.Flying, calls: calls, act: static target =>
        {
            target.RemoveOwnAbility(AbilityId.Walking);
            target.RemoveOwnAbility(AbilityId.Flying);
            target.RemoveOwnAbility(AbilityId.Swimming);
        });
        Give(owner, abilityId: AbilityId.Swimming, calls: calls);
        Give(owner, abilityId: AbilityId.Vision, calls: calls);

        if (startsDay)
        {
            owner.TriggerNewDay();
        }
        else
        {
            owner.TriggerNewTurn(PlayerId.FromInt32(1));
        }

        // Walking stands before Flying, so it had its call already.
        Assert.Equal([AbilityId.Walking, AbilityId.Flying, AbilityId.Vision], calls);
        Assert.Equal(AbilityId.Vision, Assert.Single(owner.OwnAbilities).AbilityId);
    }

    // The rule does not depend on the place of an ability in the catalog, so an ability of a mod follows it too.
    [Fact]
    public void AnAbilityThatCameDuringTheWalkWaitsForTheNextOne()
    {
        List<AbilityId> calls = [];
        AbilityOwner owner = NewOwner();
        Probe late = Create(AbilityId.Swimming, calls: calls);
        Give(owner, abilityId: AbilityId.Walking, calls: calls, act: target => target.AddOwnAbility(late));
        Give(owner, abilityId: AbilityId.Vision, calls: calls);

        owner.TriggerNewTurn(PlayerId.FromInt32(1));
        Assert.DoesNotContain(AbilityId.Swimming, collection: calls);

        calls.Clear();
        owner.TriggerNewTurn(PlayerId.FromInt32(1));
        Assert.Equal(owner.OwnAbilities.Select(static ability => ability.AbilityId), calls);
        Assert.Contains(AbilityId.Swimming, collection: calls);
    }

    [Fact]
    public void TheDataOfDefaultAbilitiesStandsInTheOrderOfTheCatalog()
    {
        AbilityOwner source = NewOwner();
        AbilityOwner owner = NewOwner();
        AbilityId[] abilityIds = [AbilityId.Vision, AbilityId.Walking, AbilityId.Swimming];
        foreach (AbilityId abilityId in abilityIds)
        {
            Give(source, abilityId: abilityId, calls: []);
            source.AddAbilityData(new DurationAbilityData(null) { Holder = EngineFixture.Engine, AbilityId = (ushort)abilityId.Value, Duration = 2 });
        }

        owner.UpdateDefaultAbilities(source);

        List<AbilityId> dataIds = [];
        for (AbilityData? data = owner.AbilityData; data is not null; data = data.Next)
        {
            dataIds.Add(Assert.NotNull(data.GetAbilityId()));
        }

        // Each new item goes to the front of the data, and the walk ends with the first ability.
        Assert.Equal([.. abilityIds.OrderBy(static abilityId => abilityId.Value)], dataIds);
        Assert.Equal(dataIds, owner.OwnAbilities.Select(static ability => ability.AbilityId));
    }

    [Fact]
    public void TheOwnerTypeTakesAwayWhatItRefuses()
    {
        AbilityOwner owner = NewOwner();
        Give(owner, abilityId: AbilityId.Walking, calls: []);
        Give(owner, abilityId: AbilityId.Vision, calls: []);

        // An owner without a type takes no ability at all.
        owner.ValidateOwnerTypeAbilities();

        Assert.Empty(owner.OwnAbilities);
    }

    // The set and the question about one ability go different ways through the items, and they agree.
    [Fact]
    public void AHeroHasWhatIsOwnWornAndUsableInTheBag()
    {
        Hero hero = new(null) { Holder = EngineFixture.Engine };
        Item helmet = new(null) { Holder = EngineFixture.Engine };
        Item potion = new(null) { Holder = EngineFixture.Engine, ItemType = ItemType.Use };
        Item sword = new(null) { Holder = EngineFixture.Engine, ItemType = ItemType.Attack };
        helmet.SetArrayOwner(hero.HeroItems, index: 0);
        potion.SetArrayOwner(hero.Inventory, index: 0);
        sword.SetArrayOwner(hero.Inventory, index: 1);
        Probe walking = Register(AbilityId.Walking);
        hero.AddOwnAbility(walking);
        helmet.AddOwnAbility(Register(AbilityId.Vision));
        potion.AddOwnAbility(Register(AbilityId.Swimming));
        potion.AddOwnAbility(walking);
        sword.AddOwnAbility(Register(AbilityId.Strike));

        Assert.Equal([AbilityId.Walking, AbilityId.Swimming, AbilityId.Vision], hero.AvailableAbilities.Select(static ability => ability.AbilityId));
        for (int i = 0; i < 147; i++)
        {
            AbilityId abilityId = AbilityId.FromInt32(i);
            bool isAvailable = hero.AvailableAbilities.Contains(abilityId);
            Assert.Equal(isAvailable, actual: hero.HasAbility(abilityId));
            Assert.Equal(isAvailable, actual: hero.GetAbilityEnabled(abilityId));
            Assert.Equal(isAvailable, actual: hero.GetAbilityOwner(abilityId) is not null);
        }
    }

    // An enabled ability counts once for the hero, also when several of its owners have it.
    [Fact]
    public void AHeroCountsAnAbilityOfTwoOwnersOnce()
    {
        HeroResource resource = new(null) { Holder = EngineFixture.Engine };
        Hero hero = new(null) { Holder = EngineFixture.Engine, HeroResource = resource, UnitAttack = 3 };
        Item helmet = new(null) { Holder = EngineFixture.Engine };
        helmet.SetArrayOwner(hero.HeroItems, index: 0);
        int attack = hero.GetAttack();
        Probe strong = Register(AbilityId.Vision, attack: 2);
        helmet.AddOwnAbility(strong);
        Assert.Equal(attack + 2, actual: hero.GetAttack());
        hero.AddOwnAbility(strong);
        Assert.Equal(attack + 2, actual: hero.GetAttack());
    }

    // Combat.pas 1500 walks from the end of the catalog to its start and stops at the first answer.
    [Theory]
    [InlineData(CombatModes.Melee, true, new[] { 107 })]
    [InlineData(CombatModes.LongRange, false, new[] { 107, 7 })]
    public void AUnitInABattleAsksForItsCombatModesFromTheEnd(CombatModes modes, bool isSupported, int[] asked)
    {
        List<AbilityId> calls = [];
        using FastBattle battle = new(null) { Holder = EngineFixture.Engine };
        CombatUnit combatUnit = new(battle.CombatData.CombatObjects) { Holder = EngineFixture.Engine, Combat = battle };
        Unit unit = new(null) { Holder = EngineFixture.Engine, UnitResource = new UnitResource(null) { Holder = EngineFixture.Engine } };
        unit.SetHitPoints(3);
        unit.AddOwnAbility(Create(AbilityId.FromInt32(7), calls: calls, combatMode: CombatMode.Melee));
        unit.AddOwnAbility(Create(AbilityId.FromInt32(107), calls: calls, combatMode: CombatMode.Melee));
        combatUnit.SetUnit(unit);

        Assert.Equal(isSupported, actual: combatUnit.SupportCombatMode(modes));
        Assert.Equal(asked, calls.Select(static abilityId => abilityId.Value));
    }

    // The question which owner has the higher level goes to the registry of the pack.
    private Probe Register(AbilityId abilityId, int attack = 0)
    {
        List<Ability?> registry = EngineFixture.Engine.GamePack.AbilityControl.Abilities;
        while (abilityId.Value >= registry.Count)
        {
            registry.Add(null);
        }

        Probe ability = Create(abilityId, calls: [], attack: attack);
        _replaced.Add((abilityId.Value, registry[abilityId.Value]));
        registry[abilityId.Value] = ability;
        return ability;
    }

    private static AbilityOwner NewOwner() => new(null) { Holder = EngineFixture.Engine };

    private void Give(AbilityOwner owner, AbilityId abilityId, List<AbilityId> calls, Action<AbilityOwner>? act = null)
        => owner.AddOwnAbility(Create(abilityId, calls: calls, act: act));

    private Probe Create(AbilityId abilityId, List<AbilityId> calls, Action<AbilityOwner>? act = null, int attack = 0, CombatMode combatMode = CombatMode.None)
    {
        Probe ability = new(abilityId, calls: calls, act: act, attack: attack, combatMode: combatMode);
        _created.Add(ability);
        return ability;
    }

    private sealed class Probe(AbilityId abilityId, List<AbilityId> calls, Action<AbilityOwner>? act, int attack, CombatMode combatMode) : Ability(null, holder: EngineFixture.Engine, abilityId: abilityId)
    {
        public override int GetAttack(AbilityOwner? owner) => attack;

        public override CombatMode GetCombatMode(AbilityOwner? owner)
        {
            calls.Add(AbilityId);
            return combatMode;
        }

        public override void NewDay(AbilityOwner owner) => Act(owner);

        public override void NewTurn(AbilityOwner owner, PlayerId player) => Act(owner);

        private void Act(AbilityOwner owner)
        {
            calls.Add(AbilityId);
            act?.Invoke(owner);
        }
    }
}
