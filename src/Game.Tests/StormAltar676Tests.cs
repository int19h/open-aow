using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using Aow.Engine;
using Aow.Engine.Collections;
using Aow.Formats;
using Aow.Formats.Tree;
using Aow.Game.Audio;
using Aow.Game.Combat;
using Aow.Game.Commands;
using Aow.Game.Draw;
using Aow.Game.Draw.Animations;
using Aow.Game.Draw.Images;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Net;
using Aow.Game.Saves;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.Units;
using Aow.Game.World.Map;
using Aow.Game.World.Movement;
using Aow.Game.World.Structures;
using Aow.Game.World.Terrain;
using Aow.Platform;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>Issue 676: Altar in the whole game.</summary>
public sealed class StormAltar676Tests(ITestOutputHelper output) : StormFinish676TestBase(output)
{
    [InstalledCreateFact]
    public Task ACancelledSecondTargetLeavesTheStormOfTheAltar() => RunAlone(static (form, report) => PlayAltar(form, report, clicks: false));

    [InstalledCreateFact]
    public Task ASecondTargetOfTheAltarLeavesTheStorm() => RunAlone(static (form, report) => PlayAltar(form, report, clicks: true));

    // The mana goes while the event of the altar waits. The event refuses without an error, and the next choice of the altar
    // is no storm.
    [InstalledCreateFact]
    public Task AnAltarThatCannotPayLeavesItsNextTarget() => RunAlone(static (form, report) =>
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        (AltarOfIce altar, ArmyHexSprite army, WaitingEvent waiting) = WaitWithATarget(form, report);
        _ = altar.Target();
        map.Players[altar.Player].MagicControl.SetMana(0);
        waiting.IsDone = true;
        Run(form, count: 60);
        Note(form, report, label: $"refused, second choice open={altar.Targeting}, hit points {CountHitPoints(army)}");
        Assert.DoesNotContain("Exception", actualString: report.ToString());
        Assert.True(altar.Targeting, userMessage: report.ToString());
        map.TargetSelection.Deactivate();
        AssertWindowsOpen(form, report);
    });

    // The second choice opens when the altar is charged and its storm is free. The first storm takes the charge, so the
    // choice closes, and no click pays the full price.
    [InstalledCreateFact]
    public Task AFreeChoiceOfTheAltarClosesWhenItsStormStarts() => RunAlone(static (form, report) =>
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        (AltarOfIce altar, ArmyHexSprite army, WaitingEvent waiting) = WaitWithATarget(form, report, isCharged: true);
        MapCoordinate target = army.Location;
        int mana = map.Players[altar.Player].MagicControl.Mana;
        Assert.Equal(0, actual: altar.TargetMana());
        _ = altar.Target();
        Assert.True(altar.Targeting);
        waiting.IsDone = true;
        AwaitStorm(form);
        Note(form, report, label: $"the storm runs, choice open={altar.Targeting}, price {altar.TargetMana()}");
        Assert.False(altar.Targeting);
        RunStorm(form, report, caster: null);
        AssertWindowsOpen(form, report);
        Assert.Equal(mana, actual: map.Players[altar.Player].MagicControl.Mana);

        _ = altar.Target();
        Assert.True(altar.Targeting);
        Click(map, target);
        AwaitStorm(form);
        RunStorm(form, report, caster: null);
        Assert.Equal(mana - 500, actual: map.Players[altar.Player].MagicControl.Mana);
    });

    [InstalledCreateFact]
    public Task ARefusedTargetOfTheAltarKeepsTheChoice() => RunAlone(static (form, report) =>
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        (AltarOfIce altar, ArmyHexSprite army, WaitingEvent waiting) = WaitWithATarget(form, report);
        MapCoordinate target = army.Location;
        _ = altar.Target();
        Click(map, target);
        waiting.IsDone = true;
        AwaitStorm(form);
        RunStorm(form, report, caster: null);
        int hitPoints = CountHitPoints(army);
        CloseAllWindows(form);
        Click(map, target);
        AwaitStorm(form);
        Note(form, report, label: $"clicked again, choice open={map.TargetSelection.Status.Contains(TargetSelectionStatuses.Activated)}");
        Assert.Equal(1, actual: CountStorms(map));
        RunStorm(form, report, caster: null);
        Assert.True(CountHitPoints(army) < hitPoints, userMessage: report.ToString());
        AssertWindowsOpen(form, report);
    });

    [InstalledCreateFact]
    public Task ARefusedTargetOfASpellKeepsTheChoice() => RunAlone(static (form, report) =>
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        PlaySimultaneously(form);
        Hero caster = PlaceCaster(map);
        MapCoordinate target = caster.Location;
        caster.SetHitPoints(100);
        WaitingEvent waiting = AddWaitingEvent(form);
        StormSpell spell = map.Engine.GamePack.SpellControl.GetSpell<StormSpell>(SpellId.LightningStorm);
        Assert.True(spell.Activate(caster));
        Click(map, target);
        Assert.False(map.TargetSelection.Status.Contains(TargetSelectionStatuses.Activated));
        Assert.True(spell.Activate(caster));
        Click(map, target);
        waiting.IsDone = true;
        AwaitStorm(form);
        RunStorm(form, report, caster);
        CloseAllWindows(form);
        Click(map, target);
        AwaitStorm(form);
        Note(form, report, label: $"clicked again, choice open={map.TargetSelection.Status.Contains(TargetSelectionStatuses.Activated)}");
        Assert.Equal(1, actual: CountStorms(map));
        RunStorm(form, report, caster);
        AssertWindowsOpen(form, report);
    });
}
