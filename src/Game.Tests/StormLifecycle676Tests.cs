using Aow.Formats;
using Aow.Game.Draw.Animations;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.UI.Dialogs;
using Aow.Game.World.Map;
using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>Issue 676: storms end and release their locks and images when casters die, events fail, and maps close or load.</summary>
public sealed class StormLifecycle676Tests(ITestOutputHelper output) : StormFinish676TestBase(output)
{
    // A dead hero stays registered, so the event still finds him and the storm runs to its end.
    [InstalledCreateFact]
    public Task AFireStormThatKillsItsCasterEnds() => RunAlone(static (form, report) =>
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        Hero caster = PlaceCaster(map);
        Cast(map, caster, spellId: SpellId.FireStorm, target: caster.Location);
        RunStorm(form, report, caster);
        Assert.True(caster.HasLeftGame, userMessage: report.ToString());
        AssertWindowsOpen(form, report);
    });

    // The player of the caster loses the game with the leader, and the caster becomes independent.
    [InstalledCreateFact]
    public Task AStormThatKillsTheLeaderOfItsCasterEnds() => RunAlone(static (form, report) =>
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        PlayerId human = map.SeatedPlayer!.Value;
        Hero caster = PlaceCaster(map);
        Leader leader = map.Players[human].Leader!;
        MapCoordinate place = leader.Location;
        _ = report.AppendLine($"leader at {place}");
        leader.SetHitPoints(1);
        Cast(map, caster, spellId: SpellId.FireStorm, target: place with { MapLevel = 0 });
        if (place.MapLevel != 0)
        {
            Assert.Fail("The leader is underground.");
        }

        RunStorm(form, report, caster);
        Assert.True(leader.HasLeftGame, userMessage: report.ToString());
        Note(form, report, label: $"status {map.Players[human].GameOverStatus}, game {map.GameStatus}, caster of {caster.Player}");
        Assert.Equal(0, actual: CountStorms(map));
    });

    [InstalledCreateFact]
    public Task ALeaderWhoDiesOfHisOwnStormEndsTheGame() => RunAlone(static (form, report) =>
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        PlayerId human = map.SeatedPlayer!.Value;
        map.Players[human].MagicControl.CheatEnabled = true;
        Leader leader = map.Players[human].Leader!;
        leader.SetHitPoints(1);
        Cast(map, caster: leader, spellId: SpellId.FireStorm, target: leader.Location);
        RunStorm(form, report, caster: leader);
        Assert.True(leader.HasLeftGame, userMessage: report.ToString());
        Run(form, count: 5);
        Note(form, report, label: $"status {map.Players[human].GameOverStatus}, game {map.GameStatus}");
        Assert.Equal(0, actual: CountStorms(map));
    });

    // The game catches a failure inside an event, shows it and goes on.
    [InstalledCreateFact]
    public Task AStormThatFailsGivesTheWindowsBack() => RunAlone(static (form, report) =>
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        Hero caster = PlaceCaster(map);
        MapCoordinate place = caster.Location;
        FailingTarget failing = new() { Holder = map };
        Assert.True(map.PlaceHex(failing, place.X, place.Y, mapLevel: 0));
        Cast(map, caster, spellId: SpellId.IceStorm, target: place);
        RunStorm(form, report, caster);
        failing.Dispose();
        Assert.Equal(1, actual: failing.FailureCount);
        AssertWindowsOpen(form, report);
    });

    // Every kind of storm ends before its start, after it, in the middle and after its end, and it can end twice.
    [InstalledCreateFact]
    public Task AStormGivesTheLockAndTheImagesBackOnce() => RunAlone(static (form, report) =>
    {
        UIContext ui = form.UI;
        StrategicMap map = ui.Engine.StrategicMap;
        Hero caster = PlaceCaster(map);
        MapCoordinate place = caster.Location;
        foreach (SpellId spellId in new[] { SpellId.FireStorm, SpellId.IceStorm, SpellId.DeathStorm, SpellId.DivineStorm, SpellId.LightningStorm, SpellId.Pestilence })
        {
            foreach (int frameCount in new[] { -1, 0, 5, 100 })
            {
                int lockCount = map.AILockCount;
                Storm storm = ui.Engine.GamePack.SpellControl.GetSpell<StormSpell>(spellId).CreateStorm();
                if (frameCount >= 0)
                {
                    storm.InitializeStorm(caster.Player, place.X, place.Y, mapLevel: 0);
                    Assert.Equal(lockCount + 1, actual: map.AILockCount);
                }

                bool isOver = false;
                for (int i = 0; i < frameCount && !isOver; i++)
                {
                    isOver = !storm.UpdateStorm();
                }

                // A storm of blasts and a storm of lightning hold a library while they run.
                Assert.Equal(frameCount >= 0 && storm is BlastStorm or LightningStorm, actual: HoldsImages(storm));
                Assert.Equal(frameCount == 100, actual: isOver);
                if (isOver)
                {
                    storm.FinalizeStorm();
                }

                storm.Dispose();
                storm.Dispose();
                _ = report.AppendLine($"{spellId} after {frameCount} frames: locks={map.AILockCount}, images={HoldsImages(storm)}");
                Assert.Equal(lockCount, actual: map.AILockCount);
                Assert.False(HoldsImages(storm));
                Assert.Equal(0, actual: CountStorms(map));
                CloseAllWindows(form);
            }
        }

        MissingStorm missing = new() { Holder = map };
        _ = Assert.ThrowsAny<Exception>(() => missing.InitializeStorm(caster.Player, place.X, place.Y, mapLevel: 0));
        missing.Dispose();
        AssertWindowsOpen(form, report);
    });

    [InstalledCreateFact]
    public Task AMapThatClosesInAStormGivesTheImagesBack() => RunAlone(static (form, report) =>
    {
        UIContext ui = form.UI;
        StrategicMap map = ui.Engine.StrategicMap;
        Hero caster = PlaceCaster(map);
        Cast(map, caster, spellId: SpellId.IceStorm, target: caster.Location);
        Run(form, count: 5);
        QueueWindow(map, reported: static () => { });
        Note(form, report, label: "in the storm");
        Storm storm = Assert.Single(FindStorms(map));
        Assert.True(HoldsImages(storm));
        Assert.True(map.HasPendingEventLogs);
        map.ExecutingEventLog += (_, _) => report.AppendLine("a window opened");

        string name = SaveName(ui);
        ui.Engine.SaveHsm(name, progress: null, profile: GameProfile.WorldMap);
        Load(ui, name: name);
        Note(form, report, label: "loaded");
        Assert.NotSame(map, ui.Engine.StrategicMap);
        Assert.DoesNotContain("a window opened", report.ToString(), comparisonType: StringComparison.Ordinal);
        Assert.True(storm.IsDisposed);
        Assert.False(HoldsImages(storm));
        AssertWindowsOpen(form, report);
    });

    // A storm that nothing runs any more stood on the map after the fault. No save stores it.
    [InstalledCreateFact]
    public Task ASaveWithAStormOnTheMapLoadsWithoutIt() => RunAlone(static (form, report) =>
    {
        UIContext ui = form.UI;
        StrategicMap map = ui.Engine.StrategicMap;
        Hero caster = PlaceCaster(map);
        MapCoordinate place = caster.Location;
        foreach (SpellId spellId in new[] { SpellId.FireStorm, SpellId.IceStorm, SpellId.DeathStorm, SpellId.DivineStorm, SpellId.LightningStorm, SpellId.Pestilence })
        {
            Storm storm = ui.Engine.GamePack.SpellControl.GetSpell<StormSpell>(spellId).CreateStorm();
            storm.InitializeStorm(caster.Player, place.X, place.Y, mapLevel: 0);
            for (int i = 0; i < 5; i++)
            {
                Assert.True(storm.UpdateStorm());
            }
        }

        Note(form, report, label: "left on the map");
        Assert.Equal(6, actual: CountStorms(map));
        string name = SaveName(ui);
        ui.Engine.SaveHsm(name, progress: null, profile: GameProfile.WorldMap);
        Load(ui, name: name);
        Note(form, report, label: "loaded");
        Assert.Equal(0, actual: CountStorms(ui.Engine.StrategicMap));
        AssertWindowsOpen(form, report);
    });
}
