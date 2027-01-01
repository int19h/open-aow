using System.Runtime.CompilerServices;
using System.Text;
using Aow.Game.Combat;
using Aow.Game.Draw;
using Aow.Game.Events;
using Aow.Game.Magic.Abilities;
using Aow.Game.Magic.Spells;
using Aow.Game.Session;
using Aow.Game.UI.Controls;
using Aow.Game.UI.Dialogs;
using Aow.Game.World.Map;
using Aow.Game.World.Structures;
using Aow.Platform;

using Xunit.Abstractions;

namespace Aow.Game.Tests;

/// <summary>
/// Issue 751 in the whole game: after a battle nothing keeps the battle, and after a world is closed nothing keeps the
/// world. The garbage collector takes both while the game goes on.
/// </summary>
public sealed class EventWindowMemory751Tests(ITestOutputHelper output) : EventWindowLock680TestBase(output)
{
    [InstalledCreateFact]
    public Task NothingKeepsABattleThatIsOver() => RunAlone(PlayForgottenBattles);

    [InstalledCreateFact]
    public Task NothingKeepsAQuickBattleThatIsOver() => RunAlone(PlayForgottenQuickBattle);

    [InstalledCreateFact]
    public Task NothingKeepsAWorldThatIsClosed() => RunAlone(PlayForgottenWorlds);

    [InstalledCreateFact]
    public Task AModuleThatFailsToForgetAWorldStopsNeitherTheOthersNorTheLoad() => RunAlone(PlayFailingModule);

    private static void PlayForgottenBattles(MainForm form, StringBuilder report)
    {
        AssertForgotten(form, objects: FightTacticalBattle(form, report), label: "tactical battle", report: report);
        Assert.NotNull(form.UI.Engine.StrategicMapOrNull);
    }

    private static void PlayForgottenQuickBattle(MainForm form, StringBuilder report)
    {
        AssertForgotten(form, objects: FightQuickBattle(form), label: "quick battle", report: report);
        AssertForgotten(form, objects: ReplayLastBattle(form), label: "replay of the quick battle", report: report);
        Assert.NotNull(form.UI.Engine.StrategicMapOrNull);
    }

    private static void PlayForgottenWorlds(MainForm form, StringBuilder report)
    {
        string save = SaveName(form);
        _ = FightTacticalBattle(form, report);
        AssertForgotten(form, objects: LeaveForTitle(form), label: "title after a battle", report: report);

        LoadWorld(form, save);
        NameTheWorldInEveryWindow(form);
        AssertForgotten(form, objects: LeaveForTitle(form), label: "title after every window", report: report);
        Assert.False(form.UI.MessageDialog.Window.Visible);

        LoadWorld(form, save);
        StartBattle(form, report: report);
        AssertForgotten(form, objects: LeaveForTitle(form), label: "title out of a battle", report: report);

        LoadWorld(form, save);
        AssertForgotten(form, objects: ReplaceWorld(form, save), label: "another game", report: report);

        StartBattle(form, report: report);
        AssertForgotten(form, objects: ReplaceWorld(form, save), label: "another game out of a battle", report: report);
        Assert.NotNull(form.UI.Engine.StrategicMapOrNull);
    }

    private static void PlayFailingModule(MainForm form, StringBuilder report)
    {
        string save = SaveName(form);
        NameTheWorldInEveryWindow(form);
        AssertForgotten(form, objects: LoadBesideAFailingModule(form, save), label: "another game", report: report);

        // The control of the battle map hears the end of the world after the modules do.
        StartBattle(form, report: report);
        AssertForgotten(form, objects: LoadBesideAFailingModule(form, save), label: "another game out of a battle", report: report);
    }

    // The failing module stands for the popup menus, before every module that shows the world. Nothing reads the menus
    // while a game loads.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<WeakReference> LoadBesideAFailingModule(MainForm form, string save)
    {
        UIContext ui = form.UI;
        StrategicMap closed = ui.Engine.StrategicMap;
        List<WeakReference> objects = WeakReferences(WorldObjects(closed));
        List<DataModule?> modules = (List<DataModule?>)MemberNames.Field(typeof(UIContext), name: "_modules")!.GetValue(ui)!;
        PopupWindows menus = ui.PopupWindows;
        int slot = modules.IndexOf(menus);
        Assert.InRange(slot, low: 0, high: modules.IndexOf(ui.ScannerWindow));
        WarningLogger warnings = new();
        using FailingModule failing = new(ui);
        modules[slot] = failing;
        try
        {
            using IDisposable logger = warnings.Isolate();
            Assert.True(General.LoadGame(ui.General, name: save).Loaded);
        }
        finally
        {
            modules[slot] = menus;
        }

        Assert.NotSame(closed, ui.Engine.StrategicMap);
        Assert.Equal(1, actual: failing.CallCount);
        _ = Assert.Single(warnings.Errors, static error => error?.Message == FailingModule.Failure);
        General.StartGame(ui.General);
        Run(form, count: 10);
        ui.NewTurnDialog.Window.Visible = false;
        Run(form, count: 5);
        return objects;
    }

    // Both sides play with the computer to the end, so units die and every rule of a battle runs.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<WeakReference> FightTacticalBattle(MainForm form, StringBuilder report)
    {
        UIContext ui = form.UI;
        StrategicMap map = ui.Engine.StrategicMap;
        StartBattle(form, report: report);
        List<WeakReference> objects = WeakReferences(BattleObjects(map));
        CombatMap battle = map.CombatMap!;
        for (int i = 0; i < battle.Players.Count; i++)
        {
            battle.Players.GetPlayers(CombatPlayerId.FromInt32(i)).SetAuto(true);
        }

        ui.Engine.Hooks.SuppressAI = false;
        int frameCount = 0;
        for (; frameCount < 20_000 && map.CombatMap is not null; frameCount++)
        {
            Run(form, count: 1);
        }

        ui.Engine.Hooks.SuppressAI = true;
        Note(ui, label: $"tactical battle of {frameCount} frames", report: report);
        Assert.Null(map.CombatMap);
        return WithoutSurvivors(objects);
    }

    // The battle is over when its window opens, and the window plays a copy of it. The logbook of the player changes
    // while the battle still runs.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<WeakReference> FightQuickBattle(MainForm form)
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        Player human = map.Players[map.SeatedPlayer!.Value];
        List<WeakReference> objects = [];
        human.LogbookChanged += NoteBattle;
        SmallBattleWindowTests.Fight(form, partyCount: 2);
        human.LogbookChanged -= NoteBattle;
        Assert.NotEmpty(objects);
        Assert.Null(map.Combat);
        return [.. WithoutSurvivors(objects), .. WatchBattle(form)];

        void NoteBattle(object? sender, EventArgs e) => objects.AddRange(map.Combat is null ? [] : WeakReferences(BattleObjects(map)));
    }

    // The player opens the battle again from the logbook.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<WeakReference> ReplayLastBattle(MainForm form)
    {
        StrategicMap map = form.UI.Engine.StrategicMap;
        EventLogbook logbook = map.Players[map.SeatedPlayer!.Value].EventLogbook;
        CombatEventLog log = Enumerable.Range(0, count: logbook.Count).Select(index => logbook[index]).OfType<CombatEventLog>().Last();
        Assert.True(log.Execute(isImmediate: false, trigger: ExecuteTrigger.User, done: null));
        Run(form, count: 5);
        return WatchBattle(form);
    }

    // The window plays its copy of the battle to the end and closes.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<WeakReference> WatchBattle(MainForm form)
    {
        FastBattleWindow dialog = form.UI.FastBattleWindow;
        Assert.True(dialog.MainWindow.Visible);
        CombatViewer viewer = (CombatViewer)MemberNames.Field(typeof(FastBattleWindow), name: "_viewer")!.GetValue(dialog)!;
        // The window keeps one empty battle for its next copy.
        List<WeakReference> objects = WeakReferences(ObjectsOf(viewer.Combat).Where(copy => copy != viewer.Combat));
        for (int i = 0; i < 5_000 && viewer.Position < viewer.EndPosition; i++)
        {
            Run(form, count: 1);
        }

        Assert.Equal(viewer.EndPosition, viewer.Position);
        dialog.CloseButClick();
        return objects;
    }

    // Each window that names an object of the world after it closes shows one, and the player selects one of each kind.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void NameTheWorldInEveryWindow(MainForm form)
    {
        UIContext ui = form.UI;
        StrategicMap map = ui.Engine.StrategicMap;
        PlayerId human = map.SeatedPlayer!.Value;
        Player player = map.Players[human];
        for (int i = 0; i < 60 && !ui.HeroJoinDialog.Window.Visible; i++)
        {
            Synchronize(() => player.MakeHeroEmerge(Player.HeroEmergeMode.Normal));
            Run(form, count: 3);
        }

        Assert.True(ui.HeroJoinDialog.Window.Visible);
        ui.HeroJoinDialog.Window.Visible = false;

        Hero hero = map.UnitControl.Units.OfType<Hero>().First(unit => unit.Player == human && unit.ArmyOwner is not null);
        hero.UpgradePending = true;
        HeroUpgradeEventLog upgrade = new(null, holder: map) { Player = human, UnitId = hero.UnitId, OldLevel = 1, NewLevel = 2, UpgradeDay = map.Day };
        HeroUpgradeDialog.ShowHeroUpgrade(ui.HeroUpgradeDialog, eventLog: upgrade, completed: null);
        Assert.True(ui.HeroUpgradeDialog.Window.Visible);
        ui.HeroUpgradeDialog.Window.Visible = false;

        PlayerId other = Computer(map);
        player.PlayerSeen(other);
        ui.RelationWindow.ShowPlayerActions(other);
        PlayerStructure place = MapObjects(map).OfType<PlayerStructure>().First(static structure => structure is not City);
        Synchronize(() => place.SetPlayer(human));
        ui.RealmWindow.UpdateCities();
        ui.RealmWindow.UpdatePlaces();
        ui.RealmWindow.UpdateHeroes();
        MagicWindow.RefreshMagicWindow(ui.MagicWindow);

        PlayerStructure[] structures = [.. Enumerable.Range(0, count: player.Structures.Count).Select(index => player.Structures[index])];
        ui.MapEvents.TheMapStructureSelected(structures[0]);
        ui.MapEvents.TheMapStructureSelected(structures[^1]);
        ItemHexSprite bag = new(null) { Holder = map };
        ui.InfoWindow.ItemBag = bag;

        // An item in the hand of the unit window leads to the map.
        Item item = SmallUnitWindowTests.PutItemsOnTheGround(map, hero: hero, count: 1)[0];
        UnitWindow unitWindow = SmallUnitWindowTests.OpenItems(form, hero: hero);
        CheckBox slot = unitWindow.InventoryPanel.Children.OfType<CheckBox>().First(box => box.Tag == item.ItemId);
        slot.Checked = true;
        unitWindow.Gnd1Change(slot);
        Assert.Same(slot, unitWindow.HeldSlot);
        unitWindow.MainWindow.Visible = false;
        ui.General.SelectedUnit = hero;
        ui.General.UnitList = hero.ArmyOwner;
        Assert.True(ui.RelationWindow.ActionsList.Items.Count > 0, userMessage: "actions");
        Assert.True(ui.RealmWindow.CityNameList.Items.Count > 0, userMessage: "cities");
        Assert.True(ui.RealmWindow.PlaceNameList.Items.Count > 0, userMessage: "places");
        Assert.True(ui.RealmWindow.HeroNameList.Items.Count > 0, userMessage: "heroes");
        Assert.True(ui.MagicWindow.PowerSourceList.Items.Count > 0, userMessage: "power");

        // A message waits behind a notice that has no log.
        _ = ui.MessageDialog.MessageMemo.Items.Add("notice");
        ui.MessageDialog.Window.Visible = true;
        MessageDialog.ShowMessageEvent(ui.MessageDialog, eventLog: new MessageEventLog(null, holder: map), done: null);

        // One spell of each kind that asks for a target on the map. The last choice is open when the world closes.
        Hero caster = map.UnitControl.Units.OfType<Hero>().First(static unit => unit.IsInPlay && unit.Location is { IsPlaced: true, MapLevel: 0 });
        foreach (SpellId spell in new[] { SpellId.FireStorm, SpellId.FireBarrier, SpellId.Anarchy })
        {
            map.TargetSelection.Deactivate();
            Assert.True(ui.Engine.GamePack.SpellControl[spell].Activate(caster), userMessage: $"{spell}");
        }

        void Synchronize(Action change)
        {
            map.SynchronizeBegin();
            try
            {
                change();
            }
            finally
            {
                map.SynchronizeEnd();
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<WeakReference> LeaveForTitle(MainForm form)
    {
        List<WeakReference> objects = WeakReferences(WorldObjects(form.UI.Engine.StrategicMap));
        form.UI.General.ReturnToTitle();
        Assert.Null(form.UI.Engine.StrategicMapOrNull);
        return objects;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<WeakReference> ReplaceWorld(MainForm form, string save)
    {
        List<WeakReference> objects = WeakReferences(WorldObjects(form.UI.Engine.StrategicMap));
        LoadWorld(form, save);
        return objects;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void LoadWorld(MainForm form, string save)
    {
        Assert.True(General.LoadGame(form.UI.General, name: save).Loaded);
        General.StartGame(form.UI.General);
        Run(form, count: 10);
        form.UI.NewTurnDialog.Window.Visible = false;
        Run(form, count: 5);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static IEnumerable<object> BattleObjects(StrategicMap map)
    {
        IEnumerable<object> objects = ObjectsOf(map.Combat!);
        return map.CombatMap is not { } combatMap ? objects : [.. objects, combatMap, .. MapObjects(combatMap)];
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static IEnumerable<object> ObjectsOf(Battle battle)
    {
        List<CombatObject> fighters = [.. Enumerable.Range(0, count: battle.CombatData.Count).Select(index => battle.CombatData[index])];
        return [battle, .. fighters, .. fighters.OfType<CombatUnit>().Select(static unit => unit.Troop)];
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string SaveName(MainForm form) => form.UI.Engine.StrategicMap.FileName;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static IEnumerable<object> WorldObjects(StrategicMap map)
    {
        IEnumerable<object> battle = map.Combat is null ? [] : BattleObjects(map);
        return [map, .. MapObjects(map), .. map.Players.GameIds.Select(player => map.Players[player]), .. MapObjects(map).OfType<ArmyHexSprite>().SelectMany(static army => army.Army.Units), .. battle];
    }

    // Every level, every field and what stands on it.
    private static List<object> MapObjects(GameMap map)
    {
        List<object> objects = [];
        for (int i = 0; i < map.MapContainer.LevelCount; i++)
        {
            MapLevel level = map.MapContainer[i];
            objects.Add(level);
            for (int y = 0; y < level.Height; y++)
            {
                for (int x = 0; x < level.Width; x++)
                {
                    MapField field = level.GetField(x, y);
                    objects.Add(field);
                    objects.AddRange(field.HexSpriteList);
                }
            }
        }

        return objects;
    }

    // A unit that lives on belongs to the world. One that died belongs to nobody.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<WeakReference> WithoutSurvivors(List<WeakReference> objects)
        => [.. objects.Where(static reference => reference.Target is not Troop { HasLeftGame: false })];

    private static List<WeakReference> WeakReferences(IEnumerable<object> objects) => [.. objects.Distinct(ReferenceEqualityComparer.Instance).Select(static target => new WeakReference(target))];

    // The first frames after an end still work for it. A message on the screen has nothing of the battle or the world.
    private static void AssertForgotten(MainForm form, List<WeakReference> objects, string label, StringBuilder report)
    {
        Run(form, count: 10);
        HoldingPath.Collect();
        List<string> held = DescribeHeld(form, objects);
        _ = report.AppendLine($"{label}: {objects.Count} objects, {held.Count} ways that keep one");
        held.ForEach(way => report.AppendLine($"  {way}"));
        Assert.True(held.Count == 0, userMessage: $"{label}: {string.Join("\n", values: held)}");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<string> DescribeHeld(MainForm form, List<WeakReference> objects)
    {
        List<object> alive = [.. objects.Select(static reference => reference.Target).OfType<object>()];
        if (alive.Count == 0)
        {
            return [];
        }

        List<string> ways = HoldingPath.Find(alive, form);
        return ways.Count > 0 ? ways : [$"{alive.Count} objects that no root reaches: {string.Join(", ", values: alive.Take(5).Select(static target => target.GetType().Name))}"];
    }

    private sealed class FailingModule(UIContext ui) : UIModule(ui)
    {
        public const string Failure = "The module fails.";

        public int CallCount { get; private set; }

        internal override void ForgetWorld()
        {
            CallCount++;
            throw new InvalidOperationException(Failure);
        }
    }
}
