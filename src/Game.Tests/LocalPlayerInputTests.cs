using Aow.Game.Combat;
using Aow.Game.Magic.Spells;
using Aow.Game.UI;
using Aow.Game.UI.Dialogs;
using Aow.Game.Units;

namespace Aow.Game.Tests;

// Issue 349 part B, review finding 5. A caster that LocalPlayerInput hands to no dialog
// ends once: without a screen for it and with a missing UI. A handler that throws stays in the input.
[Collection("Engine")]
[EngineState]
public sealed class LocalPlayerInputTests
{
    private static UIContext MinimalUi()
    {
        UIContext ui = new(EngineFixture.Engine);
        _ = ui.Add(new MapEvents(ui));
        _ = ui.Add(new CombatMapEvents(ui));
        return ui;
    }

    // The input or the dialog that it opens ends the caster once.
    private sealed class EndedSpellCaster : SpellCaster
    {
        public EndedSpellCaster() : base(owner: null) => Holder = EngineFixture.Engine;

        internal int DisposeCount { get; private set; }

        public override void Dispose()
        {
            DisposeCount += 1;
            base.Dispose();
        }
    }

    [Fact]
    public void ACasterWithoutADialogEndsOnce()
    {
        UIContext ui = MinimalUi();
        LocalPlayerInput input = new(() => ui);
        EndedSpellCaster caster = new();
        input.ChooseSpellTargets(caster);
        Assert.Equal(1, caster.DisposeCount);
    }

    [Fact]
    public void AThrowOfTheHandlerStaysInTheInput()
    {
        UIContext ui = MinimalUi();
        LocalPlayerInput input = new(() => ui);
        input.ChooseSpellTargets(new UnitSpellCaster(null) { Holder = EngineFixture.Engine, CasterSpellId = SpellId.ConcealArea, CasterSourceId = 11 });
        input.ChooseCombatSpellTarget(new CombatSpellCaster(null) { Holder = EngineFixture.Engine, CombatCasterSpellId = SpellId.ConcealArea, CombatCasterSourceId = 11 });
    }

    [Fact]
    public void NoUiContextThrowsAndEndsTheCaster()
    {
        LocalPlayerInput input = new(() => null);
        EndedSpellCaster caster = new();
        _ = Assert.Throws<InvalidOperationException>(() => input.ChooseSpellTargets(caster));
        Assert.Equal(1, caster.DisposeCount);
    }
}
