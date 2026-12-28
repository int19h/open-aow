using Aow.Game.Combat;
using Aow.Game.Draw.Images;
using Aow.Game.Layout;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.UI;
using Aow.Game.UI.Dialogs;
using Aow.Game.UI.Grids;
using Aow.Game.Units;
using Aow.Game.World.Map;

namespace Aow.Game.Tests;

// Issue 349 part B, review finding 5, and issue 334. A spell caster or a unit selection that no dialog took
// ends: without a screen or a handler for it, with a missing UI, and when the handler or the dialog throws.
// The end gives back the hold on each target. An error of the handler stays in the input.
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

    // The UI has no dialog for the caster, so the screen throws before a dialog sees it.
    [Fact]
    public void AThrowOfTheHandlerStaysInTheInputAndEndsTheCaster()
    {
        using ShownMessages messages = new();
        UIContext ui = MinimalUi();
        LocalPlayerInput input = new(() => ui);
        (UnitSpellCaster caster, Troop target) = HoldingCaster();

        input.ChooseSpellTargets(caster);
        input.ChooseCombatSpellTarget(new CombatSpellCaster(null) { Holder = EngineFixture.Engine, CombatCasterSpellId = SpellId.ConcealArea });

        Assert.Equal(["Exception occurred during OnCastSpell event (TAoWMapControl)", "Exception occurred during OnCastSpell event (TAoWCombatMapControl)"], messages.Texts);
        Assert.True(caster.IsDisposed);
        Assert.False(target.HasHolderPin);
    }

    // The name of the caster throws, so the dialog throws after it stored the caster.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AThrowInTheSpellDialogEndsTheCasterAndClosesTheWindow(bool isOpen)
    {
        using ShownMessages messages = new();
        UIContext ui = new(EngineFixture.Engine);
        CastUnitSpellDialog dialog = LoadDialog(ui, dialog: new CastUnitSpellDialog(ui));
        (UnitSpellCaster shownCaster, Troop shownTarget) = HoldingCaster();
        dialog.Caster = shownCaster;
        dialog.Window.Visible = isOpen;
        (UnitSpellCaster caster, Troop target) = HoldingCaster();

        new LocalPlayerInput(() => ui).ChooseSpellTargets(caster);

        Assert.Equal(["Exception occurred during OnCastSpell event (TAoWMapControl)"], messages.Texts);
        Assert.False(dialog.Window.Visible);
        Assert.Null(dialog.CasterOrNull);
        Assert.True(shownCaster.IsDisposed);
        Assert.False(shownTarget.HasHolderPin);
        Assert.True(caster.IsDisposed);
        Assert.False(target.HasHolderPin);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnActivationThatNoHandlerTookEndsAtTheMapControl(bool handlerThrows)
    {
        using ShownMessages messages = new();
        using MapControl control = new(null!);
        if (handlerThrows)
        {
            control.AbilityActivated += static _ => throw new InvalidOperationException("handler");
        }

        (UnitSelectionActivation activation, Troop target) = HoldingActivation();

        control.StrategicMap_AbilityActivated(sender: null, e: new AbilityActivationEventArgs(activation));

        Assert.Equal(handlerThrows ? ["Exception occurred during OnActivateAbility event (TAoWMapControl)"] : [], messages.Texts);
        Assert.True(activation.IsDisposed);
        Assert.False(target.HasHolderPin);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnActivationThatNoHandlerTookEndsAtTheMap(bool handlerThrows)
    {
        using StrategicMap map = new(null, holder: EngineFixture.Engine);
        if (handlerThrows)
        {
            map.AbilityActivated += static (_, _) => throw new InvalidOperationException("handler");
        }

        (UnitSelectionActivation activation, Troop target) = HoldingActivation();

        Exception? error = Record.Exception(() => map.OnAbilityActivated(activation));

        Assert.Equal(handlerThrows, actual: error is InvalidOperationException);
        Assert.True(activation.IsDisposed);
        Assert.False(target.HasHolderPin);
    }

    // The name of the source throws, so the dialog throws after it stored the activation.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AThrowInTheSelectionDialogEndsTheActivationAndClosesTheWindow(bool isOpen)
    {
        using ShownMessages messages = new();
        UIContext ui = new(EngineFixture.Engine);
        UnitSelectionDialog dialog = LoadDialog(ui, dialog: new UnitSelectionDialog(ui));
        dialog.Window.Visible = isOpen;
        using MapControl control = new(null!);
        control.AbilityActivated += ui.MapEvents.TheMapActivateAbility;
        (UnitSelectionActivation activation, Troop target) = HoldingActivation();

        control.StrategicMap_AbilityActivated(sender: null, e: new AbilityActivationEventArgs(activation));

        Assert.Equal(["Exception occurred during OnActivateAbility event (TAoWMapControl)"], messages.Texts);
        Assert.False(dialog.Window.Visible);
        Assert.Null(dialog.EventOrNull);
        Assert.True(activation.IsDisposed);
        Assert.False(target.HasHolderPin);
    }

    // The end of the object throws too. The error of the open or of the handler is the one that goes on.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFailedEndOfTheCasterDoesNotHideTheErrorOfTheDialog(bool isOpen)
    {
        UIContext ui = new(EngineFixture.Engine);
        CastUnitSpellDialog dialog = LoadDialog(ui, dialog: new CastUnitSpellDialog(ui));
        dialog.Window.Visible = isOpen;
        FailingEndCaster caster = new() { CasterUnit = new NamelessHero() };

        Exception? error = Record.Exception(() => MapEvents.ShowUnitSpellCaster(dialog, caster));

        Assert.Equal("name", actual: error?.Message);
        Assert.True(caster.EndCount > 0);
        Assert.False(dialog.Window.Visible);
    }

    [Fact]
    public void AFailedEndOfTheCasterDoesNotHideTheMessageOfTheInput()
    {
        using ShownMessages messages = new();
        UIContext ui = MinimalUi();

        new LocalPlayerInput(() => ui).ChooseSpellTargets(new FailingEndCaster());

        Assert.Equal(["Exception occurred during OnCastSpell event (TAoWMapControl)"], messages.Texts);
    }

    [Fact]
    public void AFailedEndOfTheActivationDoesNotHideTheErrorOfTheHandler()
    {
        using ShownMessages messages = new();
        using StrategicMap map = new(null, holder: EngineFixture.Engine);
        map.AbilityActivated += static (_, _) => throw new InvalidOperationException("handler");
        using MapControl control = new(null!);
        control.AbilityActivated += static _ => throw new InvalidOperationException("handler");

        Exception error = Assert.Throws<InvalidOperationException>(() => map.OnAbilityActivated(new FailingEndActivation()));
        control.StrategicMap_AbilityActivated(sender: null, e: new AbilityActivationEventArgs(new FailingEndActivation()));

        Assert.Equal("handler", actual: error.Message);
        Assert.Equal(["Exception occurred during OnActivateAbility event (TAoWMapControl)"], messages.Texts);
    }

    // A hero in play, whose name throws.
    private sealed class NamelessHero : Hero
    {
        public NamelessHero() : base(owner: null)
        {
            Holder = EngineFixture.Engine;
            UnitStatus = UnitStatuses.Registered;
        }

        public override string GetName() => throw new InvalidOperationException("name");
    }

    private sealed class FailingEndCaster : UnitSpellCaster
    {
        public FailingEndCaster() : base(owner: null) => Holder = EngineFixture.Engine;

        internal int EndCount { get; private set; }

        public override void Dispose()
        {
            EndCount += 1;
            base.Dispose();
            // The hide of the window ends the caster again, as the guarded lists allow.
            if (EndCount == 1)
            {
                throw new InvalidOperationException("end");
            }
        }
    }

    private sealed class FailingEndActivation : AbilityActivation
    {
        public FailingEndActivation() : base(owner: null) => Holder = EngineFixture.Engine;

        public override void Dispose() => throw new InvalidOperationException("end");
    }

    private static (UnitSpellCaster Caster, Troop Target) HoldingCaster()
    {
        UnitSpellCaster caster = new(null) { Holder = EngineFixture.Engine, CasterSpellId = SpellId.ConcealArea, CasterUnit = new NamelessHero() };
        Troop target = new(null) { Holder = EngineFixture.Engine };
        _ = caster.TargetUnits.AddUnit(target);
        Assert.True(target.HasHolderPin);
        return (caster, target);
    }

    private static (UnitSelectionActivation Activation, Troop Target) HoldingActivation()
    {
        UnitSelector selector = new(EngineFixture.Engine);
        using UnitUserList noUnits = new(null) { Holder = EngineFixture.Engine };
        selector.Setup(new NamelessHero(), units: noUnits.Units);
        Troop target = new(null) { Holder = EngineFixture.Engine };
        _ = selector.Units.AddUnit(target);
        Assert.True(target.HasHolderPin);
        return (new UnitSelectionActivation(null) { Holder = EngineFixture.Engine, UnitSelector = selector }, target);
    }

    private static TDialog LoadDialog<TDialog>(UIContext ui, TDialog dialog)
        where TDialog : UIModule, ILayoutModule
    {
        string previousImagePath = ImageLibraries.BaseImageLibraryPath;
        try
        {
            ImageLibraries.BaseImageLibraryPath = EngineFixture.Root + Path.DirectorySeparatorChar;
            LayoutSession session = new();
            _ = ui.Load(session, module: new UIGraphics());
            _ = ui.Load(session, module: new UIFonts());
            _ = ui.Load(session, module: new General(ui));
            _ = ui.Add(new MapEvents(ui));
            return ui.Load(session, module: dialog);
        }
        finally
        {
            ImageLibraries.BaseImageLibraryPath = previousImagePath;
        }
    }

    private sealed class ShownMessages : IDisposable
    {
        private readonly Action<string> _previous = LegacyApplication.MessageHandler;

        public ShownMessages() => LegacyApplication.MessageHandler = Texts.Add;

        internal List<string> Texts { get; } = [];

        public void Dispose() => LegacyApplication.MessageHandler = _previous;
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
