using Aow.Engine.Nodes;
using Aow.Game.Combat;
using Aow.Game.Combat.Actions;
using Aow.Game.Magic.Spells;

namespace Aow.Game.Tests;

[Collection("Engine")]
[EngineState]
public sealed class CombatActionFactoryTests
{
    // A spell id from the damage branch cannot become an exclusive action.
    [Fact]
    public void AWrongBranchCastThrowsInvalidCast()
    {
        CombatSpell spell = new(null, holder: EngineFixture.Engine, spellId: SpellId.Fireball);
        CombatObject source = new(null) { Holder = EngineFixture.Engine };
        CombatObject target = new(null) { Holder = EngineFixture.Engine };
        InvalidCastException error = Assert.Throws<InvalidCastException>(() =>
            spell.CreateCombatAction<ExclusiveCombatSpellCombatAction>(source, target, chargeMana: false));
        Assert.StartsWith("Unable to cast object of type", error.Message);
    }

    // The battle files the action in its logbook before it runs it.
    [Fact]
    public void AnActionWhoseRunThrowsStaysInTheLogbook()
    {
        Battle battle = new(null) { Holder = EngineFixture.Engine };
        battle.SetLogCombatActions(1);
        ThrowingAction action = new(null) { Holder = EngineFixture.Engine };

        _ = Assert.Throws<InvalidOperationException>(() => battle.ExecuteCombatAction(action));

        Assert.Same(action, Assert.Single(battle.Logbook.Actions.Actions));
    }

    private sealed class ThrowingAction(CustomNode? owner) : CombatAction(owner)
    {
        protected override void ExecuteCore(Battle combat) => throw new InvalidOperationException("execute");
    }
}
