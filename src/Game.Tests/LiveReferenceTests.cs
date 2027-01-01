using Aow.Engine.Nodes;
using Aow.Game.AI.Groups;
using Aow.Game.Combat;
using Aow.Game.Magic;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.Text;
using Aow.Game.Units;

namespace Aow.Game.Tests;

/// <summary>
/// The members that hold one live object where the original kept its id, with an object that ends while the member
/// names it (issue 331). The original looked the id up again and found nothing, or found the dead hero that stays
/// listed.
/// </summary>
[Collection("Engine")]
[EngineState]
public sealed class LiveReferenceTests
{
    private const int CasterId = 40;

    private const int ShipId = 77;

    // The ways in which a unit is over for the player.
    public enum Ending
    {
        LeavesTheMap,
        LeavesItsIdToANewUnit,
        DiesAndStaysListed,
    }

    [Fact]
    public void AHuntTargetIsFoundInItsList()
    {
        using UnitMapScope scope = new();
        Unit hunted = scope.Register(NewUnit(unitId: 11));
        using HuntAIGroup group = new(null) { Holder = EngineFixture.Engine };
        HuntTarget target = new(hunted);
        group.Targets.Add(target);

        Assert.Contains(target, collection: group.Targets);
        Assert.DoesNotContain(new HuntTarget(hunted), collection: group.Targets);
    }

    // The first test after the end of a dead hero answers true and drops the unit, and the next one answers false, as
    // the comparison of the found hero with the dropped unit did in the original (AIGroup.pas:4301).
    [Theory]
    [InlineData(Ending.LeavesTheMap, false)]
    [InlineData(Ending.LeavesItsIdToANewUnit, false)]
    [InlineData(Ending.DiesAndStaysListed, true)]
    public void AMovingUnitThatEndsIsLost(Ending ending, bool isValidOnce)
    {
        using UnitMapScope scope = new();
        Hero hero = scope.Register(NewHero(unitId: CasterId));
        using AIMoveExecutorUnit entry = new(null) { Holder = EngineFixture.Engine };
        entry.Initialize(hero, x: 0, y: 0, mapLevel: 0);
        Assert.True(entry.Validate());
        Assert.Same(hero, entry.Troop);

        End(scope, troop: hero, ending);

        Assert.Equal(isValidOnce, actual: entry.Validate());
        Assert.Null(entry.Troop);
        Assert.Equal(AIMoveExecutorUnitStatus.Lost, actual: entry.Status);
        Assert.False(entry.Validate());
    }

    [Theory]
    [InlineData(Ending.LeavesTheMap)]
    [InlineData(Ending.LeavesItsIdToANewUnit)]
    [InlineData(Ending.DiesAndStaysListed)]
    public void AGroupTakesNoTransporterThatEnded(Ending ending)
    {
        using UnitMapScope scope = new();
        using AIGroup group = new(null) { Holder = EngineFixture.Engine, Player = PlayerId.Player1 };
        Ship ship = scope.Register(NewShip());
        Assert.True(group.CanUseTransporter(ship));
        ship.Player = PlayerId.Player2;
        Assert.False(group.CanUseTransporter(ship));
        ship.Player = PlayerId.Player1;

        End(scope, troop: ship, ending);

        Assert.False(group.CanUseTransporter(ship));
    }

    [Fact]
    public void AGroupForgetsALeaderAndATransporterThatEnd()
    {
        using UnitMapScope scope = new();
        Unit first = scope.Register(NewUnit(unitId: 11));
        Unit second = scope.Register(NewUnit(unitId: 12));
        Ship ship = scope.Register(NewShip());
        using AIGroup group = new(null) { Holder = EngineFixture.Engine, GroupId = 5, Player = PlayerId.Player1 };
        _ = group.AddUnit(second);
        group.SetLeader(second);
        _ = group.AddChild(first);
        group.AddTransporter(ship);
        Assert.Equal((12, ShipId), actual: (group.StoredLeaderId, group.StoredTransporterId));

        _ = group.DeleteUnit(ship);
        Assert.Null(group.Transporter);
        Assert.Equal(-1, actual: group.StoredTransporterId);

        group.SetLeader(first);
        Assert.Equal(11, actual: group.StoredLeaderId);
        group.Clear();
        Assert.Null(group.Leader);
        Assert.Equal(-1, actual: group.StoredLeaderId);
    }

    // The units of a loaded map join their groups one after the other. A group whose transporter never comes keeps
    // the id, writes it again and is not empty.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ALoadedGroupKeepsTheIdOfItsTransporterUntilTheUnitJoins(bool joins)
    {
        using UnitMapScope scope = new();
        Ship ship = scope.Register(NewShip());
        using AIGroup saved = new(null) { Holder = EngineFixture.Engine, GroupId = 5, Player = PlayerId.Player1, StoredLeaderId = 11 };
        saved.AddTransporter(ship);
        byte[] image = Image(saved);
        _ = saved.DeleteUnit(ship);

        using AIGroup loaded = new(null) { Holder = EngineFixture.Engine };
        EngineFixture.Engine.ReadObjectImage(image, engineObject: loaded, progress: null, classTable: "game");
        Assert.Null(loaded.Transporter);
        Assert.Equal((11, ShipId), actual: (loaded.StoredLeaderId, loaded.StoredTransporterId));
        if (joins)
        {
            _ = loaded.AddUnit(ship);
        }
        else
        {
            loaded.ValidateEmpty();
        }

        Assert.Same(joins ? ship : null, loaded.Transporter);
        Assert.Equal(ShipId, actual: loaded.StoredTransporterId);
        Assert.False(loaded.Status.Contains(AIGroupStatuses.Empty));
        loaded.Status = saved.Status & ~AIGroupStatuses.Empty;
        Assert.Equal(ShipId, actual: Reloaded(loaded).StoredTransporterId);
    }

    [Theory]
    [InlineData(Ending.LeavesTheMap)]
    [InlineData(Ending.LeavesItsIdToANewUnit)]
    [InlineData(Ending.DiesAndStaysListed)]
    public void ACasterThatEndsWhileThePlayerChoosesCastsNothing(Ending ending)
    {
        using UnitMapScope scope = new();
        Hero hero = scope.Register(NewHero(unitId: CasterId));
        SpellCaster[] casters =
        [
            new UnitSpellCaster(null) { Holder = EngineFixture.Engine, CasterUnit = hero },
            new DisjunctionSpellCaster(null) { Holder = EngineFixture.Engine, CasterUnit = hero },
            new CosmagicSurgerySpellCaster(null) { Holder = EngineFixture.Engine, CasterUnit = hero, Target = hero },
        ];
        Assert.All(casters, caster => Assert.Same(hero, caster.Source));
        Assert.All(casters, static caster => Assert.True(caster.Valid()));

        End(scope, troop: hero, ending);

        Assert.All(casters, static caster => Assert.Null(caster.Source));
        Assert.All(casters, static caster => Assert.False(caster.Valid()));
        Assert.All(casters, static caster => Assert.False(caster.CanCast().IsAllowed));
        Assert.All(casters, static caster => caster.Dispose());
    }

    // A caster that changed its player is still the caster, and the cast reads the player that it has then.
    [Fact]
    public void ACasterOfAnotherPlayerIsStillTheCaster()
    {
        using UnitMapScope scope = new();
        Hero hero = scope.Register(NewHero(unitId: CasterId));
        using UnitSpellCaster caster = new(null) { Holder = EngineFixture.Engine, CasterUnit = hero };

        hero.Player = PlayerId.Player2;

        Assert.Same(hero, caster.Source);
        Assert.Equal(PlayerId.Player2, actual: caster.Source!.Player);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnEnchantmentThatEndsIsNoChoiceAnyMore(bool leavesItsId)
    {
        using UnitMapScope scope = new();
        Hero hero = scope.Register(NewHero(unitId: CasterId));
        GlobalEnchantmentList enchantments = scope.Map.GlobalMagicControl.Enchantments;
        GlobalEnchantment chosen = NewEnchantment();
        _ = enchantments.AddChild(chosen);
        using DisjunctionSpellCaster caster = new(null) { Holder = EngineFixture.Engine, CasterUnit = hero, Enchantment = chosen };
        Assert.Same(chosen, caster.SelectedEnchantment());

        _ = enchantments.RemoveChild(chosen);
        if (leavesItsId)
        {
            _ = enchantments.AddChild(NewEnchantment());
        }

        Assert.Null(caster.SelectedEnchantment());
        Verdict verdict = caster.CanCast();
        Assert.False(verdict.IsAllowed);
        Assert.Equal(PortText.EnchantmentNoLongerActive, verdict.Text);
        chosen.Dispose();
    }

    // The selection ends and does not refuse the hex.
    [Theory]
    [InlineData(Ending.LeavesTheMap)]
    [InlineData(Ending.LeavesItsIdToANewUnit)]
    [InlineData(Ending.DiesAndStaysListed)]
    public void ATargetSelectionEndsWithItsCaster(Ending ending)
    {
        using UnitMapScope scope = new();
        Hero hero = scope.Register(NewHero(unitId: CasterId));
        using HexSpell spell = new(EngineFixture.Engine);
        TargetSelectionControl control = scope.Map.TargetSelection;
        control.Source = hero;
        control.Changed += spell.TargetSelection_Changed;

        End(scope, troop: hero, ending);

        Assert.True(spell.OnValidateTarget(control, x: 0, y: 0, mapLevel: 0));
        Assert.Equal(0, actual: control.ChangedHandlerCount);
    }

    [Theory]
    [InlineData(null, 1)]
    [InlineData(Ending.LeavesTheMap, 0)]
    [InlineData(Ending.LeavesItsIdToANewUnit, 0)]
    [InlineData(Ending.DiesAndStaysListed, 0)]
    public void AGlobalTargetSpellAsksNoTargetForACasterThatEnded(Ending? ending, int expectedCount)
    {
        using UnitMapScope scope = new();
        Hero hero = scope.Register(NewHero(unitId: CasterId));
        using CountingTargetSpell spell = new(EngineFixture.Engine);
        scope.Map.TargetSelection.Source = hero;
        if (ending is { } kind)
        {
            End(scope, troop: hero, ending: kind);
        }

        spell.TargetSelection_Changed(scope.Map.TargetSelection, new TargetSelectionChangedEventArgs { Change = TargetSelectionChange.Selected });

        Assert.Equal(expectedCount, actual: spell.SelectedCount);
    }

    // A spell reads its caster from the control, so the control names it in each event of the choice, the last one too.
    [Fact]
    public void AChoiceNamesItsCasterUntilItsLastEventIsOver()
    {
        using NetworkTroopHoldTests.NetworkWorld world = new(PlayMode.Turn, seatedPlayer: PlayerId.Player1);
        (_, Unit caster) = world.PlaceArmy(x: 1, y: 1, player: PlayerId.Player1);
        TargetSelectionControl selection = world.Map.TargetSelection;
        List<(TargetSelectionChange Change, object? Source)> events = [];
        selection.Changed += (_, e) => events.Add((e.Change, selection.Source));
        selection.Source = caster;

        selection.Activate();
        selection.Deactivate();

        Assert.Equal([(TargetSelectionChange.Activated, caster), (TargetSelectionChange.Deactivated, caster)], events);
        Assert.Null(selection.Source);
    }

    // The field that is attacked can lose its owner between the request and the battle. The original keeps -1 for its
    // player and stores it as the byte 255.
    [Fact]
    public void ABattlePlaceWithoutAPlayerIsStoredAsBefore()
    {
        using CombatPlayer place = new(null) { Holder = EngineFixture.Engine, Player = null };
        byte[] image = EngineFixture.Engine.WriteObjectImage(place, progress: null, classTable: "game");
        using CombatPlayer independent = new(null) { Holder = EngineFixture.Engine, Player = PlayerId.Independent };
        byte[] independentImage = EngineFixture.Engine.WriteObjectImage(independent, progress: null, classTable: "game");

        using CombatPlayer loaded = new(null) { Holder = EngineFixture.Engine };
        EngineFixture.Engine.ReadObjectImage(image, engineObject: loaded, progress: null, classTable: "game");

        Assert.Null(loaded.Player);
        Assert.Contains((byte)255, collection: image);
        Assert.DoesNotContain((byte)255, collection: independentImage);
    }

    private static AIGroup Reloaded(AIGroup group)
    {
        AIGroup loaded = new(null) { Holder = EngineFixture.Engine };
        EngineFixture.Engine.ReadObjectImage(Image(group), engineObject: loaded, progress: null, classTable: "game");
        return loaded;
    }

    private static byte[] Image(AIGroup group) => EngineFixture.Engine.WriteObjectImage(group, progress: null, classTable: "game");

    private static void End(UnitMapScope scope, Troop troop, Ending ending)
    {
        if (ending == Ending.DiesAndStaysListed)
        {
            troop.UnitStatus |= UnitStatuses.Killed;
            return;
        }

        scope.Map.UnitControl.UnregisterUnit(troop);
        if (ending == Ending.LeavesItsIdToANewUnit)
        {
            Unit successor = scope.Register(NewUnit(unitId: troop.UnitId));
            Assert.Same(successor, scope.Map.UnitControl.FindUnitInPlay(troop.UnitId));
        }
    }

    private static Unit NewUnit(int unitId) => new(null) { Holder = EngineFixture.Engine, UnitId = unitId, Player = PlayerId.Player1 };

    private static Ship NewShip() => new() { Holder = EngineFixture.Engine, UnitId = ShipId, Player = PlayerId.Player1 };

    private static Hero NewHero(int unitId) => new(null)
    {
        Holder = EngineFixture.Engine,
        UnitId = unitId,
        Player = PlayerId.Player1,
        HeroResource = new HeroResource(null) { Holder = EngineFixture.Engine },
    };

    private static GlobalEnchantment NewEnchantment()
        => new(null) { Holder = EngineFixture.Engine, EnchantmentId = 7, EnchantmentType = GlobalEnchantmentType.Flood };

    private sealed class Ship() : Unit(null)
    {
        public override bool IsTransporter() => true;
    }

    private sealed class HexSpell(EngineObject holder) : UnitSpell(null, holder: holder, spellId: SpellId.Haste);

    private sealed class CountingTargetSpell(EngineObject holder) : GlobalTargetSpell(null, holder: holder, spellId: SpellId.Flood)
    {
        public int SelectedCount { get; private set; }

        public override bool TargetSelected(Troop source, int x, int y, int mapLevel)
        {
            SelectedCount++;
            return false;
        }
    }
}
